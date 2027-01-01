using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Submissions.Messages;
using StackDuel.Server.Platform.Messaging;

namespace StackDuel.Server.Features.Execution.Processing;

internal sealed partial class SubmissionConsumer(
    IMessageBus bus,
    SubmissionMessageHandler handler,
    ExecutionEngineRegistry engines,
    IConfiguration configuration,
    ILogger<SubmissionConsumer> logger
) : BackgroundService
{
    private const int DefaultConcurrency = 4;
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (configuration["Execution:RunWorker"] is "false" or "False")
            return;

        if (engines.Names.Length == 0 || !bus.IsConfigured)
        {
            LogNotConfigured(logger);
            return;
        }

        int concurrency =
            int.TryParse(configuration["Execution:Concurrency"], out int configured) && configured > 0
                ? configured
                : DefaultConcurrency;

        await using IAsyncDisposable? created = await SubscribeAsync<SubmissionCreatedMessage>(
            concurrency,
            stoppingToken
        );
        await using IAsyncDisposable? continued = await SubscribeAsync<SubmissionJobContinuationMessage>(
            concurrency,
            stoppingToken
        );

        await Task.Delay(Timeout.Infinite, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private async Task<IAsyncDisposable?> SubscribeAsync<T>(int concurrency, CancellationToken stoppingToken)
        where T : class, ISubmissionMessage
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                return await bus.SubscribeAsync<T>(handler.HandleAsync, concurrency, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogUnreachable(logger, exception, T.QueueName);
                await Task.Delay(ReconnectDelay, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
            catch (OperationCanceledException) { }
        }

        return null;
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Code cannot be run until an execution engine and a message bus are configured."
    )]
    private static partial void LogNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not listen to {Queue}. Trying again shortly.")]
    private static partial void LogUnreachable(ILogger logger, Exception exception, string queue);
}
