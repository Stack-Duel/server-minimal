using System.Collections.Concurrent;
using Azure.Messaging.ServiceBus;

namespace StackDuel.Server.Platform.Messaging;

internal sealed partial class AzureServiceBusMessageBus(
    IConfiguration configuration,
    ILogger<AzureServiceBusMessageBus> logger
) : IMessageBus, IAsyncDisposable
{
    private const string ConnectionStringKey = "MessageBus:AzureServiceBus:ConnectionString";
    private static readonly TimeSpan MaxLockRenewal = TimeSpan.FromMinutes(10);

    private readonly Lazy<ServiceBusClient> _client = new(() =>
        new ServiceBusClient(configuration[ConnectionStringKey])
    );
    private readonly ConcurrentDictionary<string, ServiceBusSender> _senders = new();

    public bool IsConfigured => !string.IsNullOrWhiteSpace(configuration[ConnectionStringKey]);

    public Task PublishAsync<T>(T message, TimeSpan delay, CancellationToken cancellationToken)
        where T : class, IMessage
    {
        ServiceBusMessage envelope = new(MessageSerializer.Serialize(message)) { ContentType = "application/json" };

        if (delay > TimeSpan.Zero)
            envelope.ScheduledEnqueueTime = DateTimeOffset.UtcNow + delay;

        return _senders
            .GetOrAdd(T.QueueName, queue => _client.Value.CreateSender(queue))
            .SendMessageAsync(envelope, cancellationToken);
    }

    public async Task<IAsyncDisposable> SubscribeAsync<T>(
        Func<T, CancellationToken, Task> handle,
        int concurrency,
        CancellationToken cancellationToken
    )
        where T : class, IMessage
    {
        ServiceBusProcessor processor = _client.Value.CreateProcessor(
            T.QueueName,
            new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = false,
                MaxConcurrentCalls = concurrency,
                MaxAutoLockRenewalDuration = MaxLockRenewal,
            }
        );

        processor.ProcessMessageAsync += delivery => HandleAsync(delivery, handle);
        processor.ProcessErrorAsync += error =>
        {
            LogError(logger, error.Exception, error.EntityPath);
            return Task.CompletedTask;
        };

        try
        {
            await processor.StartProcessingAsync(cancellationToken);
        }
        catch
        {
            await processor.DisposeAsync();
            throw;
        }

        return processor;
    }

    public async ValueTask DisposeAsync()
    {
        if (_client.IsValueCreated)
            await _client.Value.DisposeAsync();
    }

    private static async Task HandleAsync<T>(ProcessMessageEventArgs delivery, Func<T, CancellationToken, Task> handle)
        where T : class, IMessage
    {
        if (MessageSerializer.TryDeserialize<T>(delivery.Message.Body.ToMemory().Span) is not { } message)
        {
            await delivery.DeadLetterMessageAsync(
                delivery.Message,
                "Unreadable",
                cancellationToken: CancellationToken.None
            );
            return;
        }

        try
        {
            await handle(message, delivery.CancellationToken);
        }
        catch
        {
            await delivery.AbandonMessageAsync(delivery.Message, cancellationToken: CancellationToken.None);
            throw;
        }

        await delivery.CompleteMessageAsync(delivery.Message, CancellationToken.None);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Azure Service Bus reported an error for {Queue}.")]
    private static partial void LogError(ILogger logger, Exception exception, string queue);
}
