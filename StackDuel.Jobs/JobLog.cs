using Microsoft.Extensions.Logging;

namespace StackDuel.Jobs;

internal static partial class JobLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Job {JobName} stopped before completing.")]
    public static partial void Stopped(ILogger logger, string jobName);

    [LoggerMessage(Level = LogLevel.Error, Message = "Job {JobName} failed.")]
    public static partial void Failed(ILogger logger, Exception exception, string jobName);
}
