using StackDuel.Server.Platform.Messaging;

namespace StackDuel.Server.Features.Submissions.Messages;

internal interface ISubmissionMessage : IMessage
{
    Guid SubmissionId { get; }

    int Tries { get; }
}

internal sealed record SubmissionCreatedMessage(Guid SubmissionId, int Tries = 0) : ISubmissionMessage
{
    public static string QueueName => "submission-created";
}

internal sealed record SubmissionJobContinuationMessage(Guid SubmissionId, int Tries = 0) : ISubmissionMessage
{
    public static string QueueName => "submission-job-continuation";
}
