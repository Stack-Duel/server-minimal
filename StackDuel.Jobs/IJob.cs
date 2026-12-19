namespace StackDuel.Jobs;

public interface IJob
{
    string Name { get; }

    Task RunAsync(CancellationToken cancellationToken);
}
