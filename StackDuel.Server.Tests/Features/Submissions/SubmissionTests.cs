using StackDuel.Server.Features.Submissions.Domain.Entities;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Submissions.Domain.Events;

namespace StackDuel.Server.Tests.Features.Submissions;

public sealed class SubmissionTests
{
    [Theory]
    [InlineData(SubmissionStatus.Accepted, TestStatus.Accepted, TestStatus.Accepted)]
    [InlineData(SubmissionStatus.WrongAnswer, TestStatus.Accepted, TestStatus.WrongAnswer, TestStatus.RuntimeError)]
    [InlineData(SubmissionStatus.TimeLimitExceeded, TestStatus.TimeLimitExceeded, TestStatus.WrongAnswer)]
    public void TakesTheStatusOfItsFirstFailedTest(SubmissionStatus expected, params TestStatus[] tests)
    {
        Submission submission = NewSubmission();

        submission.Complete([.. tests.Select(Result)], null);

        Assert.Equal(expected, submission.Status);
        Assert.NotNull(submission.CompletedAt);
        var completed = Assert.IsType<SubmissionCompletedDomainEvent>(Assert.Single(submission.PopDomainEvents()));
        Assert.Equal(expected, completed.Status);
    }

    [Fact]
    public void CannotFinishTwice()
    {
        Submission submission = NewSubmission();
        submission.Fail();

        Assert.Equal(SubmissionStatus.Failed, submission.Status);
        Assert.Throws<InvalidOperationException>(() => submission.Complete([Result(TestStatus.Accepted)], null));
    }

    [Fact]
    public void NeedsAtLeastOneResult() => Assert.Throws<ArgumentException>(() => NewSubmission().Complete([], null));

    [Theory]
    [MemberData(nameof(Statuses))]
    public void StatusNames_RoundTrip(SubmissionStatus status) =>
        Assert.Equal(status, StatusNames.ParseStatus(status.ToName()));

    public static TheoryData<SubmissionStatus> Statuses() => [.. Enum.GetValues<SubmissionStatus>()];

    private static Submission NewSubmission() =>
        Submission.Create(Guid.NewGuid(), Guid.NewGuid(), SubmissionKind.Submit, "code");

    private static SubmissionResult Result(TestStatus status) =>
        new(Guid.NewGuid(), status, null, null, null, null, null);
}
