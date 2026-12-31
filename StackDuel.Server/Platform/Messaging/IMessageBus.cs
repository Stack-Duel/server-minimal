namespace StackDuel.Server.Platform.Messaging;

internal interface IMessage
{
    static abstract string QueueName { get; }
}

internal interface IMessageBus
{
    bool IsConfigured { get; }

    Task PublishAsync<T>(T message, TimeSpan delay, CancellationToken cancellationToken)
        where T : class, IMessage;

    Task<IAsyncDisposable> SubscribeAsync<T>(
        Func<T, CancellationToken, Task> handle,
        int concurrency,
        CancellationToken cancellationToken
    )
        where T : class, IMessage;
}
