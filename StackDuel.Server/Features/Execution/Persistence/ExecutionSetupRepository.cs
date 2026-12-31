using System.Text.Json;
using Dapper;
using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Execution.Persistence;

internal sealed record ExecutionSetup(
    ProgramSource Program,
    string EngineRuntime,
    int CpuTimeLimitMs,
    int MemoryLimitKb
);

internal sealed record ExecutionTestCase(Guid Id, string Input, string ExpectedOutput);

internal sealed record ExecutionSetupRow(
    string Language,
    string TestType,
    string? EntryPoint,
    string? Signature,
    string EngineRuntime,
    int CpuTimeLimitMs,
    int MemoryLimitKb
);

internal sealed record ExecutionTypeRow(string Name, string Encoding, string Fields, string Methods, string? Source);

internal sealed class ExecutionSetupRepository(IDbSession session)
{
    public async Task<ExecutionSetup?> FindAsync(Guid setupId, string engine, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<ExecutionSetupRow>(
            """
            select
                l.slug as language,
                s.test_type,
                s.entry_point,
                cs.definition::text as signature,
                r.engine_runtime,
                r.cpu_time_limit_ms,
                r.memory_limit_kb
            from problem_setups s
            join languages l on l.id = s.language_id
            join execution_runtimes r
                on r.engine = @engine and r.language_id = s.language_id and r.language_version = s.language_version
            left join code_signatures cs on cs.id = s.code_signature_id
            where s.id = @setupId
            """,
            new { setupId, engine },
            session.Transaction
        );

        if (row is null)
            return null;

        StoredCodeSignature? signature = row.Signature is null
            ? null
            : JsonSerializer.Deserialize(row.Signature, SignatureJsonContext.Default.StoredCodeSignature);

        return new ExecutionSetup(
            new ProgramSource(
                row.Language,
                Enum.Parse<TestType>(row.TestType, ignoreCase: true),
                row.EntryPoint,
                signature?.Parameters ?? [],
                signature?.ReturnType,
                signature?.Methods ?? [],
                await GetTypesAsync(setupId, cancellationToken)
            ),
            row.EngineRuntime,
            row.CpuTimeLimitMs,
            row.MemoryLimitKb
        );
    }

    public async Task<IReadOnlyList<ExecutionTestCase>> GetTestCasesAsync(
        Guid setupId,
        SubmissionKind kind,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var tests = await connection.QueryAsync<ExecutionTestCase>(
            """
            select tc.id, tc.input::text as input, tc.expected_output::text as expected_output
            from problem_setup_test_suites link
            join test_cases tc on tc.test_suite_id = link.test_suite_id
            where link.problem_setup_id = @setupId
              and (tc.is_sample or @includeHidden)
            order by link.position, tc.position
            """,
            new { setupId, includeHidden = kind == SubmissionKind.Submit },
            session.Transaction
        );

        return [.. tests];
    }

    private async Task<IReadOnlyList<ProgramType>> GetTypesAsync(Guid setupId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<ExecutionTypeRow>(
            """
            select
                ct.name,
                ct.encoding,
                ct.fields::text as fields,
                ct.methods::text as methods,
                source.source_code as source
            from problem_setups s
            join code_signature_types cst on cst.code_signature_id = s.code_signature_id
            join custom_types ct on ct.id = cst.custom_type_id
            left join problem_setup_type_sources link
                on link.problem_setup_id = s.id and link.custom_type_id = ct.id
            left join custom_type_sources source on source.id = link.custom_type_source_id
            where s.id = @setupId
            order by ct.name
            """,
            new { setupId },
            session.Transaction
        );

        return
        [
            .. rows.Select(type => new ProgramType(
                new CustomType(
                    type.Name,
                    Enum.Parse<ValueEncoding>(type.Encoding),
                    JsonSerializer.Deserialize(type.Fields, SignatureJsonContext.Default.IReadOnlyListTypedName)!,
                    JsonSerializer.Deserialize(type.Methods, SignatureJsonContext.Default.IReadOnlyListMethodSignature)!
                ),
                type.Source
            )),
        ];
    }
}
