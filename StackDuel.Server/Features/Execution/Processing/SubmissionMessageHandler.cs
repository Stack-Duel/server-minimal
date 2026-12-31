using StackDuel.Server.Features.Submissions.Messages;
using StackDuel.Server.Platform.Messaging;

namespace StackDuel.Server.Features.Execution.Processing;

internal sealed partial class SubmissionMessageHandler(
    IServiceScopeFactory scopes,
    IMessageBus bus,
    ILogger<SubmissionMessageHandler> logger
)
{
    private const int MaxMissingTries = 6;
    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(1);

    public async Task HandleAsync(ISubmissionMessage message, CancellationToken cancellationToken)
    {
        ProcessOutcome outcome;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            outcome = await scope
                .ServiceProvider.GetRequiredService<ExecutionProcessor>()
                .ProcessAsync(message.SubmissionId, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogError(logger, exception, message.SubmissionId);
            await RetryAsync(message);
            return;
        }

        switch (outcome)
        {
            case ProcessOutcome.ContinueIn next:
                await PublishAsync(message.SubmissionId, 0, next.Delay);
                break;
            case ProcessOutcome.Missing when message.Tries < MaxMissingTries:
                await RetryAsync(message);
                break;
            case ProcessOutcome.Missing:
                LogMissing(logger, message.SubmissionId);
                break;
        }
    }

    public static TimeSpan RetryDelay(int tries) =>
        TimeSpan.FromSeconds(Math.Min(Math.Pow(2, Math.Min(tries, 10)), MaxRetryDelay.TotalSeconds));

    private Task RetryAsync(ISubmissionMessage message) =>
        PublishAsync(message.SubmissionId, message.Tries + 1, RetryDelay(message.Tries));

    private Task PublishAsync(Guid submissionId, int tries, TimeSpan delay) =>
        bus.PublishAsync(new SubmissionJobContinuationMessage(submissionId, tries), delay, CancellationToken.None);

    [LoggerMessage(Level = LogLevel.Error, Message = "Submission {SubmissionId} hit an error and will be tried again.")]
    private static partial void LogError(ILogger logger, Exception exception, Guid submissionId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Submission {SubmissionId} was never saved, so its message was dropped."
    )]
    private static partial void LogMissing(ILogger logger, Guid submissionId);
}
