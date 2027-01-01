using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Submissions.Domain.Events;

namespace StackDuel.Server.Features.Submissions.Domain.Entities;

public sealed record SubmissionResult(
    Guid TestCaseId,
    TestStatus Status,
    string? ActualOutput,
    string? Stdout,
    string? Stderr,
    int? RuntimeMs,
    int? MemoryKb
);

public sealed class Submission : AggregateRoot
{
    public const int SourceCodeMaxBytes = 65536;

    private Submission(Guid id, Guid userId, Guid problemSetupId, SubmissionKind kind, string sourceCode)
    {
        Id = id;
        UserId = userId;
        ProblemSetupId = problemSetupId;
        Kind = kind;
        SourceCode = sourceCode;
    }

    public static Submission Create(Guid userId, Guid problemSetupId, SubmissionKind kind, string sourceCode) =>
        new(Guid.CreateVersion7(), userId, problemSetupId, kind, sourceCode);

    internal static Submission Rehydrate(
        Guid id,
        Guid userId,
        Guid problemSetupId,
        SubmissionKind kind,
        string sourceCode,
        SubmissionStatus status,
        DateTime createdAt
    ) => new(id, userId, problemSetupId, kind, sourceCode) { Status = status, CreatedAt = createdAt };

    public Guid UserId { get; }

    public Guid ProblemSetupId { get; }

    public SubmissionKind Kind { get; }

    public string SourceCode { get; }

    public SubmissionStatus Status { get; private set; } = SubmissionStatus.Queued;

    public string? CompileOutput { get; private set; }

    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; private set; }

    public IReadOnlyList<SubmissionResult> Results { get; private set; } = [];

    public bool IsFinished => Status is not (SubmissionStatus.Queued or SubmissionStatus.Running);

    public void Start()
    {
        if (Status == SubmissionStatus.Queued)
            Status = SubmissionStatus.Running;
    }

    public void Complete(IReadOnlyList<SubmissionResult> results, string? compileOutput)
    {
        if (results.Count == 0)
            throw new ArgumentException("A submission needs at least one result.", nameof(results));

        SubmissionResult? failed = results.FirstOrDefault(result => result.Status != TestStatus.Accepted);

        Results = results;
        CompileOutput = compileOutput;
        Finish(failed?.Status.ToSubmissionStatus() ?? SubmissionStatus.Accepted);
    }

    public void Fail() => Finish(SubmissionStatus.Failed);

    private void Finish(SubmissionStatus status)
    {
        if (IsFinished)
            throw new InvalidOperationException("The submission has already finished.");

        Status = status;
        CompletedAt = DateTime.UtcNow;
        AddDomainEvent(new SubmissionCompletedDomainEvent(Id, UserId, Kind, status));
    }
}
