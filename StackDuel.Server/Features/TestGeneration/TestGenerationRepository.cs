using System.Text.Json;
using Dapper;
using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Generation;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.TestGeneration;

internal sealed record ReferenceSolutionRow(
    Guid Id,
    Guid ProblemVersionId,
    Guid ProblemSetupId,
    string SourceCode,
    Guid? GeneratorVersionId,
    Guid? CheckVersionId,
    string? InputParameters,
    string? InputTemplate
);

internal sealed class TestGenerationRepository(
    IDbSession session,
    IUnitOfWork unitOfWork,
    ExecutionSetupRepository setups,
    ProblemReadRepository problems
)
{
    public async Task<TestGenerationSource?> FindAsync(
        Guid referenceSolutionId,
        string engine,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<ReferenceSolutionRow>(
            """
            select
                id,
                problem_version_id,
                problem_setup_id,
                source_code,
                generator_version_id,
                check_version_id,
                input_parameters::text as input_parameters,
                input_template
            from reference_solutions
            where id = @referenceSolutionId
            """,
            new { referenceSolutionId },
            session.Transaction
        );

        if (row is null)
            return null;

        ExecutionSetup setup = await setups.FindAsync(row.ProblemSetupId, engine, cancellationToken)
            ?? throw new TestGenerationException($"{engine} cannot run the language of the reference solution.");
        var parameters = row.InputParameters is null
            ? setup.Program.Parameters
            : JsonSerializer.Deserialize(row.InputParameters, SignatureJsonContext.Default.IReadOnlyListTypedName)!;

        if (setup.Program.TestType == TestType.Stdio && row.InputTemplate is null)
            throw new TestGenerationException("A problem that reads text needs named inputs and a template for them.");

        return new TestGenerationSource(
            setup,
            row.SourceCode,
            new InputSpecification(
                setup.Program.TestType,
                parameters,
                setup.Program.Methods,
                [.. setup.Program.Types.Select(type => type.Type)],
                await problems.GetConstraintsAsync(row.ProblemVersionId, cancellationToken),
                row.InputTemplate
            ),
            await FindScriptAsync(row.GeneratorVersionId, engine, cancellationToken),
            await FindScriptAsync(row.CheckVersionId, engine, cancellationToken),
            await GetWrittenTestsAsync(row.ProblemSetupId, cancellationToken)
        );
    }

    public async Task<Guid> ReplaceTestsAsync(
        Guid referenceSolutionId,
        TestType testType,
        long seed,
        IReadOnlyList<GeneratedTest> tests,
        CancellationToken cancellationToken
    )
    {
        Guid suiteId = Guid.CreateVersion7();
        Guid[] ids = [.. tests.Select(_ => Guid.CreateVersion7())];
        string[] inputs = [.. tests.Select(test => test.Input)];
        string[] outputs = [.. tests.Select(test => test.ExpectedOutput)];

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            select id
            from reference_solutions
            where id = @referenceSolutionId
            for update;

            update generated_test_suites
            set retired_at = now()
            where reference_solution_id = @referenceSolutionId
              and retired_at is null;

            insert into test_suites (id, name, test_type)
            values (@suiteId, 'Generated tests', @testType);

            insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output)
            select id, @suiteId, @testType, position, 'Generated ' || position, false, input::jsonb, output::jsonb
            from unnest(@ids, @inputs, @outputs) with ordinality as made (id, input, output, position);

            insert into generated_test_suites (test_suite_id, reference_solution_id, seed)
            values (@suiteId, @referenceSolutionId, @seed);
            """,
            new
            {
                referenceSolutionId,
                suiteId,
                testType = testType.ToString().ToLowerInvariant(),
                ids,
                inputs,
                outputs,
                seed,
            },
            session.Transaction
        );

        await transaction.CommitAsync(cancellationToken);

        return suiteId;
    }

    private async Task<InputScript?> FindScriptAsync(
        Guid? versionId,
        string engine,
        CancellationToken cancellationToken
    )
    {
        if (versionId is null)
            return null;

        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<InputScript>(
            """
            select l.slug as language, v.source_code, r.engine_runtime, r.cpu_time_limit_ms, r.memory_limit_kb
            from input_script_versions v
            join languages l on l.id = v.language_id
            join execution_runtimes r
                on r.engine = @engine
                and r.language_id = v.language_id
                and r.language_version = v.language_version
            where v.id = @versionId
            """,
            new { versionId, engine },
            session.Transaction
        ) ?? throw new TestGenerationException($"{engine} cannot run the language of a check or generator.");
    }

    private async Task<IReadOnlyList<WrittenTest>> GetWrittenTestsAsync(
        Guid setupId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var tests = await connection.QueryAsync<WrittenTest>(
            """
            select tc.name, tc.input::text as input, tc.expected_output::text as expected_output
            from problem_setup_test_suites link
            join test_cases tc on tc.test_suite_id = link.test_suite_id
            where link.problem_setup_id = @setupId
            order by link.position, tc.position
            """,
            new { setupId },
            session.Transaction
        );

        return [.. tests];
    }
}
