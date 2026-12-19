using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackDuel.Jobs;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
JobCatalog.Register(builder.Services);

using IHost host = builder.Build();

IJob[] jobs = [.. host.Services.GetServices<IJob>()];
string? requestedJob = args.FirstOrDefault();

if (string.IsNullOrWhiteSpace(requestedJob))
{
    await Console.Error.WriteLineAsync("Usage: StackDuel.Jobs <job-name>");
    await Console.Error.WriteLineAsync($"Jobs: {string.Join(", ", jobs.Select(job => job.Name))}");
    return ExitCodes.InvalidUsage;
}

IJob? job = jobs.SingleOrDefault(candidate => candidate.Name == requestedJob);

if (job is null)
{
    await Console.Error.WriteLineAsync($"Unknown job '{requestedJob}'.");
    await Console.Error.WriteLineAsync($"Jobs: {string.Join(", ", jobs.Select(each => each.Name))}");
    return ExitCodes.InvalidUsage;
}

using CancellationTokenSource cancellation = new();

Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

using PosixSignalRegistration termination = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
{
    context.Cancel = true;
    cancellation.Cancel();
});

ILogger logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger(job.Name);

try
{
    await job.RunAsync(cancellation.Token);
    return ExitCodes.Success;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    logger.LogWarning("Job {JobName} stopped before completing.", job.Name);
    return ExitCodes.Cancelled;
}
catch (Exception exception)
{
    logger.LogError(exception, "Job {JobName} failed.", job.Name);
    return ExitCodes.Failure;
}
