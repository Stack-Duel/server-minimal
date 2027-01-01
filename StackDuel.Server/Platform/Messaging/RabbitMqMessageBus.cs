using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace StackDuel.Server.Platform.Messaging;

internal sealed partial class RabbitMqMessageBus(IConfiguration configuration, ILogger<RabbitMqMessageBus> logger)
    : IMessageBus,
        IAsyncDisposable
{
    private const string Section = "MessageBus:RabbitMQ";
    private const int DelayQueueIdleMs = 60_000;

    private static readonly CreateChannelOptions Confirmed = new(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true
    );

    private readonly SemaphoreSlim _connecting = new(1, 1);
    private IConnection? _connection;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration[$"{Section}:Host"]);

    public async Task PublishAsync<T>(T message, TimeSpan delay, CancellationToken cancellationToken)
        where T : class, IMessage
    {
        IConnection connection = await ConnectAsync(cancellationToken);
        await using IChannel channel = await connection.CreateChannelAsync(Confirmed, cancellationToken);
        await DeclareAsync(channel, T.QueueName, null, cancellationToken);

        string target = T.QueueName;

        if (delay > TimeSpan.Zero)
        {
            int delayMs = RoundUp(delay);
            target = $"{T.QueueName}.delay.{delayMs}";
            Dictionary<string, object?> arguments = new()
            {
                ["x-message-ttl"] = delayMs,
                ["x-expires"] = delayMs + DelayQueueIdleMs,
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = T.QueueName,
            };
            await DeclareAsync(channel, target, arguments, cancellationToken);
        }

        await channel.BasicPublishAsync(
            exchange: "",
            routingKey: target,
            mandatory: true,
            basicProperties: new BasicProperties { Persistent = true },
            body: MessageSerializer.Serialize(message),
            cancellationToken: cancellationToken
        );
    }

    public async Task<IAsyncDisposable> SubscribeAsync<T>(
        Func<T, CancellationToken, Task> handle,
        int concurrency,
        CancellationToken cancellationToken
    )
        where T : class, IMessage
    {
        IConnection connection = await ConnectAsync(cancellationToken);
        IChannel channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(false, false, consumerDispatchConcurrency: (ushort)concurrency),
            cancellationToken
        );

        try
        {
            await DeclareAsync(channel, T.QueueName, null, cancellationToken);
            await channel.BasicQosAsync(0, (ushort)concurrency, false, cancellationToken);

            AsyncEventingBasicConsumer consumer = new(channel);
            consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, delivery, handle, cancellationToken);
            string tag = await channel.BasicConsumeAsync(T.QueueName, false, consumer, cancellationToken);

            return new Subscription(channel, tag);
        }
        catch
        {
            await channel.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
            await _connection.DisposeAsync();

        _connecting.Dispose();
    }

    private async Task HandleAsync<T>(
        IChannel channel,
        BasicDeliverEventArgs delivery,
        Func<T, CancellationToken, Task> handle,
        CancellationToken cancellationToken
    )
        where T : class, IMessage
    {
        if (MessageSerializer.TryDeserialize<T>(delivery.Body.Span) is not { } message)
        {
            LogUnreadable(logger, T.QueueName);
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, CancellationToken.None);
            return;
        }

        try
        {
            await handle(message, cancellationToken);
        }
        catch (Exception exception)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                LogReturned(logger, exception, T.QueueName);
                await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: true, CancellationToken.None);
            return;
        }

        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, CancellationToken.None);
    }

    private async Task<IConnection> ConnectAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } open)
            return open;

        await _connecting.WaitAsync(cancellationToken);

        try
        {
            if (_connection is not null)
                return _connection;

            ConnectionFactory factory = new()
            {
                HostName = configuration[$"{Section}:Host"]!,
                Port = int.TryParse(configuration[$"{Section}:Port"], out int port)
                    ? port
                    : AmqpTcpEndpoint.UseDefaultPort,
                VirtualHost = configuration[$"{Section}:VirtualHost"] ?? ConnectionFactory.DefaultVHost,
                UserName = configuration[$"{Section}:Username"] ?? ConnectionFactory.DefaultUser,
                Password = configuration[$"{Section}:Password"] ?? ConnectionFactory.DefaultPass,
            };

            return _connection = await factory.CreateConnectionAsync(cancellationToken);
        }
        finally
        {
            _connecting.Release();
        }
    }

    private static Task<QueueDeclareOk> DeclareAsync(
        IChannel channel,
        string queue,
        Dictionary<string, object?>? arguments,
        CancellationToken cancellationToken
    ) =>
        channel.QueueDeclareAsync(
            queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments,
            cancellationToken: cancellationToken
        );

    private static int RoundUp(TimeSpan delay)
    {
        int unit = delay < TimeSpan.FromSeconds(5) ? 100 : 1000;

        return (int)Math.Ceiling(delay.TotalMilliseconds / unit) * unit;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Dropped an unreadable message from {Queue}.")]
    private static partial void LogUnreadable(ILogger logger, string queue);

    [LoggerMessage(Level = LogLevel.Error, Message = "A message from {Queue} was put back after an error.")]
    private static partial void LogReturned(ILogger logger, Exception exception, string queue);

    private sealed class Subscription(IChannel channel, string tag) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            if (channel.IsOpen)
            {
                await channel.BasicCancelAsync(tag);
                await channel.CloseAsync();
            }

            await channel.DisposeAsync();
        }
    }
}
