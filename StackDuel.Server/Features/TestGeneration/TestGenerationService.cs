using StackDuel.Server.Features.Execution.Engines;

namespace StackDuel.Server.Features.TestGeneration;

internal sealed class TestGenerationService(TestGenerationRepository repository)
{
    public async Task<IReadOnlyList<GeneratedTest>> TryAsync(
        Guid referenceSolutionId,
        IExecutionEngine engine,
        long seed,
        int count,
        CancellationToken cancellationToken
    )
    {
        TestGenerationSource source = await FindAsync(referenceSolutionId, engine, cancellationToken);

        return await new TestGenerator(engine, source).GenerateAsync(seed, count, cancellationToken);
    }

    public async Task<Guid> RefreshAsync(
        Guid referenceSolutionId,
        IExecutionEngine engine,
        long seed,
        int count,
        CancellationToken cancellationToken
    )
    {
        TestGenerationSource source = await FindAsync(referenceSolutionId, engine, cancellationToken);
        var tests = await new TestGenerator(engine, source).GenerateAsync(seed, count, cancellationToken);

        return await repository.ReplaceTestsAsync(
            referenceSolutionId,
            source.Inputs.TestType,
            seed,
            tests,
            cancellationToken
        );
    }

    private async Task<TestGenerationSource> FindAsync(
        Guid referenceSolutionId,
        IExecutionEngine engine,
        CancellationToken cancellationToken
    ) =>
        await repository.FindAsync(referenceSolutionId, engine.Name, cancellationToken)
        ?? throw new TestGenerationException("The reference solution does not exist.");
}
