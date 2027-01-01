using StackDuel.Server.Features.Execution.Processing;
using StackDuel.Server.Features.Submissions.Messages;
using StackDuel.Server.Platform.Messaging;

namespace StackDuel.IntegrationTests.Submissions;

internal sealed record PublishedMessage(IMessage Message, TimeSpan Delay);

internal sealed class FakeMessageBus : IMessageBus
{
    private readonly Queue<PublishedMessage> _pending = new();
    private readonly Lock _gate = new();

    public bool IsConfigured => true;

    public bool IsDown { get; set; }

    public IReadOnlyCollection<PublishedMessage> Pending
    {
        get
        {
            lock (_gate)
                return [.. _pending];
        }
    }

    public Task PublishAsync<T>(T message, TimeSpan delay, CancellationToken cancellationToken)
        where T : class, IMessage
    {
        if (IsDown)
            throw new IOException("The broker is down.");

        lock (_gate)
            _pending.Enqueue(new PublishedMessage(message, delay));

        return Task.CompletedTask;
    }

    public Task<IAsyncDisposable> SubscribeAsync<T>(
        Func<T, CancellationToken, Task> handle,
        int concurrency,
        CancellationToken cancellationToken
    )
        where T : class, IMessage => throw new NotSupportedException();

    public Task DeliverNextAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        PublishedMessage next;

        lock (_gate)
            next = _pending.Dequeue();

        return services
            .GetRequiredService<SubmissionMessageHandler>()
            .HandleAsync((ISubmissionMessage)next.Message, cancellationToken);
    }
}
