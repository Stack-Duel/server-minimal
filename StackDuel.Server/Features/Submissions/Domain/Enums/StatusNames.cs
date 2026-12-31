namespace StackDuel.Server.Features.Submissions.Domain.Enums;

internal static class StatusNames
{
    public static string ToName(this SubmissionKind kind) => kind == SubmissionKind.Run ? "run" : "submit";

    public static string ToName(this SubmissionStatus status) =>
        status switch
        {
            SubmissionStatus.Queued => "queued",
            SubmissionStatus.Running => "running",
            SubmissionStatus.Accepted => "accepted",
            SubmissionStatus.WrongAnswer => "wrong_answer",
            SubmissionStatus.CompileError => "compile_error",
            SubmissionStatus.RuntimeError => "runtime_error",
            SubmissionStatus.TimeLimitExceeded => "time_limit_exceeded",
            SubmissionStatus.Failed => "failed",
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

    public static string ToName(this TestStatus status) => status.ToSubmissionStatus().ToName();

    public static SubmissionStatus ToSubmissionStatus(this TestStatus status) =>
        status switch
        {
            TestStatus.Accepted => SubmissionStatus.Accepted,
            TestStatus.WrongAnswer => SubmissionStatus.WrongAnswer,
            TestStatus.CompileError => SubmissionStatus.CompileError,
            TestStatus.RuntimeError => SubmissionStatus.RuntimeError,
            TestStatus.TimeLimitExceeded => SubmissionStatus.TimeLimitExceeded,
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };

    public static SubmissionKind ParseKind(string name) => Enum.Parse<SubmissionKind>(name, ignoreCase: true);

    public static SubmissionStatus ParseStatus(string name) =>
        Enum.Parse<SubmissionStatus>(name.Replace("_", "", StringComparison.Ordinal), ignoreCase: true);

    public static TestStatus ParseTestStatus(string name) =>
        Enum.Parse<TestStatus>(name.Replace("_", "", StringComparison.Ordinal), ignoreCase: true);
}
