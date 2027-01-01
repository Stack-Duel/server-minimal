using Microsoft.AspNetCore.SignalR;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Entities;

namespace StackDuel.Server.Features.Submissions.Realtime;

internal sealed partial class SubmissionNotifier(IHubContext<SubmissionHub> hub, ILogger<SubmissionNotifier> logger)
{
    public const string SubmissionChanged = "SubmissionChanged";

    public async Task NotifyAsync(Submission submission)
    {
        try
        {
            await hub
                .Clients.Group(SubmissionHub.GroupFor(submission.Id))
                .SendAsync(SubmissionChanged, new SubmissionChange(submission.Id, submission.Status));
        }
        catch (Exception exception)
        {
            LogNotSent(logger, exception, submission.Id);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not send the new status of submission {SubmissionId}.")]
    private static partial void LogNotSent(ILogger logger, Exception exception, Guid submissionId);
}
