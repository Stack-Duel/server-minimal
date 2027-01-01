using Dapper;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Problems.Persistence;

internal sealed record ProblemSetupRow(
    Guid Id,
    string Language,
    string LanguageVersion,
    int VersionNumber,
    string TestType,
    string StarterCode,
    string? EntryPoint,
    Guid? CodeSignatureId,
    string? Signature
);

internal sealed record CustomTypeRow(string Name, string Encoding, string Fields, string Methods);

internal sealed record SampleTestCaseRow(string Name, string Input, string ExpectedOutput);

internal sealed class ProblemSetupReadRepository(IDbSession session)
{
    public async Task<IReadOnlyList<ProblemSetupSummary>> GetCurrentAsync(
        Guid problemVersionId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var setups = await connection.QueryAsync<ProblemSetupSummary>(
            """
            select s.id, l.slug as language, l.name as language_name, s.language_version
            from problem_setups s
            join languages l on l.id = s.language_id and l.is_active
            join language_versions lv
                on lv.language_id = s.language_id and lv.version = s.language_version and lv.is_active
            where s.problem_version_id = @problemVersionId
              and s.superseded_at is null
              and exists (
                  select 1
                  from execution_runtimes r
                  join execution_pipelines p on p.engine = r.engine and p.is_active
                  where r.language_id = s.language_id and r.language_version = s.language_version
              )
            order by l.name, string_to_array(s.language_version, '.')::int[] desc
            """,
            new { problemVersionId },
            session.Transaction
        );

        return [.. setups];
    }

    public async Task<ProblemSetupRow?> FindAsync(string slug, Guid setupId, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<ProblemSetupRow>(
            """
            select
                s.id,
                l.slug as language,
                s.language_version,
                s.version_number,
                s.test_type,
                s.starter_code,
                s.entry_point,
                s.code_signature_id,
                cs.definition::text as signature
            from problems p
            join problem_versions v on v.problem_id = p.id
            join problem_setups s on s.problem_version_id = v.id
            join languages l on l.id = s.language_id
            left join code_signatures cs on cs.id = s.code_signature_id
            where lower(p.slug) = lower(@slug)
              and p.status = @status
              and p.deleted_at is null
              and p.published_at <= now()
              and s.id = @setupId
            """,
            new
            {
                slug,
                status = (short)ProblemStatus.Published,
                setupId,
            },
            session.Transaction
        );
    }

    public async Task<IReadOnlyList<CustomTypeRow>> GetCustomTypesAsync(
        Guid codeSignatureId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var types = await connection.QueryAsync<CustomTypeRow>(
            """
            select ct.name, ct.encoding, ct.fields::text as fields, ct.methods::text as methods
            from code_signature_types cst
            join custom_types ct on ct.id = cst.custom_type_id
            where cst.code_signature_id = @codeSignatureId
            order by ct.name
            """,
            new { codeSignatureId },
            session.Transaction
        );

        return [.. types];
    }

    public async Task<IReadOnlyList<SampleTestCaseRow>> GetSampleTestCasesAsync(
        Guid setupId,
        CancellationToken cancellationToken
    )
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var testCases = await connection.QueryAsync<SampleTestCaseRow>(
            """
            select tc.name, tc.input::text as input, tc.expected_output::text as expected_output
            from problem_setup_test_suites link
            join test_cases tc on tc.test_suite_id = link.test_suite_id
            where link.problem_setup_id = @setupId
              and tc.is_sample
            order by link.position, tc.position
            """,
            new { setupId },
            session.Transaction
        );

        return [.. testCases];
    }
}
