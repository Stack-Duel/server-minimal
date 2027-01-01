using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Submissions.Domain.Enums;

namespace StackDuel.Server.Features.Submissions.Domain.Events;

public sealed record SubmissionCompletedDomainEvent(
    Guid SubmissionId,
    Guid UserId,
    SubmissionKind Kind,
    SubmissionStatus Status
) : IDomainEvent;
