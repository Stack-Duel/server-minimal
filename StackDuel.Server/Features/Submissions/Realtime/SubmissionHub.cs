using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StackDuel.Server.Features.Submissions.Persistence;

namespace StackDuel.Server.Features.Submissions.Realtime;

[Authorize]
internal sealed class SubmissionHub(SubmissionReadRepository submissions) : Hub
{
    public const string Path = "/hubs/submissions";

    public static string GroupFor(Guid submissionId) => $"submission:{submissionId}";

    public async Task Watch(Guid submissionId)
    {
        string? sub = Context.User?.FindFirst("sub")?.Value;

        if (sub is null || await submissions.FindAsync(submissionId, sub, Context.ConnectionAborted) is null)
            throw new HubException("Submission not found.");

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(submissionId), Context.ConnectionAborted);
    }
}
