using StackDuel.Server.Features.Execution.Domain;

namespace StackDuel.Server.Tests.Features.Execution.Domain;

public sealed class SubmissionJobTests
{
    private static readonly DateTime Now = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly ExecutionStep[] Steps =
    [
        new(1, StepType.Submit, 2, Seconds(30), Seconds(30), Seconds(1), Seconds(10)),
        new(2, StepType.Collect, 2, Seconds(15), Seconds(60), Seconds(1), Seconds(3)),
        new(3, StepType.Evaluate, 1, Seconds(15), Seconds(15), Seconds(1), Seconds(3)),
    ];

    [Fact]
    public void RunsEveryStepInOrder()
    {
        SubmissionJob job = JobAt(1);
        List<StepType> ran = [];

        while (job.Status == JobStatus.Pending)
        {
            Assert.True(job.TryBegin(Now));
            ran.Add(job.CurrentStep!.Type);
            job.Apply(new StepResult.Succeeded(), Now);
        }

        Assert.Equal([StepType.Submit, StepType.Collect, StepType.Evaluate], ran);
        Assert.Equal(JobStatus.Completed, job.Status);
    }

    [Fact]
    public void RetriesAStep_UntilItsAttemptsRunOut()
    {
        SubmissionJob job = JobAt(1);

        job.TryBegin(Now);
        job.Apply(new StepResult.Retry("busy"), Now);

        Assert.Equal(JobStatus.Pending, job.Status);
        Assert.Equal(Seconds(1), job.Delay);

        job.TryBegin(Now);
        job.Apply(new StepResult.Retry("still busy"), Now);

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal("still busy", job.FailureReason);
        Assert.Equal([1, 2], job.Attempts.Select(attempt => attempt.Number));
    }

    [Fact]
    public void Waiting_KeepsTheSameAttempt()
    {
        SubmissionJob job = JobAt(2);

        foreach (int seconds in Enumerable.Range(0, 5))
        {
            Assert.True(job.TryBegin(Now.AddSeconds(seconds)));
            job.Apply(new StepResult.Waiting(), Now.AddSeconds(seconds));
        }

        StepAttempt attempt = Assert.Single(job.Attempts);
        Assert.Equal(AttemptStatus.Waiting, attempt.Status);
        Assert.Equal(5, attempt.Checks);
        Assert.Equal(Seconds(3), job.Delay);
    }

    [Fact]
    public void WaitingTooLong_FailsTheAttempt()
    {
        SubmissionJob job = JobAt(2);
        job.TryBegin(Now);

        job.Apply(new StepResult.Waiting(), Now.AddSeconds(60));

        Assert.Equal(AttemptStatus.Failed, Assert.Single(job.Attempts).Status);
        Assert.Equal(JobStatus.Pending, job.Status);
    }

    [Fact]
    public void Restarting_GoesBackToTheStepWithoutItsOldRuns()
    {
        SubmissionJob job = JobAt(2);
        job.State = new ExecutionState("marker", [new TestRun(Guid.NewGuid(), "token")]);
        job.TryBegin(Now);

        job.Apply(new StepResult.RestartFrom(StepType.Submit, "lost"), Now);

        Assert.Equal(StepType.Submit, job.CurrentStep!.Type);
        Assert.Empty(job.State.Runs);
    }

    [Fact]
    public void AFailedStep_EndsTheJobAtOnce()
    {
        SubmissionJob job = JobAt(1);
        job.TryBegin(Now);

        job.Apply(new StepResult.Failed("unsupported"), Now);

        Assert.Equal(JobStatus.Failed, job.Status);
    }

    [Fact]
    public void AnAttemptLeftRunning_CountsAsAbandoned()
    {
        SubmissionJob job = JobAt(1, Running(1));

        Assert.True(job.TryBegin(Now));

        Assert.Equal([AttemptStatus.Abandoned, AttemptStatus.Running], job.Attempts.Select(attempt => attempt.Status));
    }

    [Fact]
    public void AStepThatKeepsCrashing_FailsTheJob()
    {
        SubmissionJob job = JobAt(1, Running(1) with { Status = AttemptStatus.Abandoned }, Running(2));

        Assert.False(job.TryBegin(Now));
        Assert.Equal(JobStatus.Failed, job.Status);
    }

    [Fact]
    public void AMissingStep_FailsTheJob()
    {
        SubmissionJob job = JobAt(9);

        Assert.False(job.TryBegin(Now));
        Assert.Equal(JobStatus.Failed, job.Status);
    }

    private static StepAttempt Running(int number) =>
        new(1, StepType.Submit, number, AttemptStatus.Running, 0, null, Now, null);

    private static TimeSpan Seconds(int seconds) => TimeSpan.FromSeconds(seconds);

    private static SubmissionJob JobAt(short position, params StepAttempt[] attempts) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "judge0", position, ExecutionState.Empty, Steps, attempts);
}
