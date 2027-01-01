using Dapper;
using Npgsql;

namespace StackDuel.IntegrationTests.Problems;

internal sealed record SeedTestCase(string Input, string ExpectedOutput, bool IsSample = true);

internal sealed record SeedCustomType(string Name, string Encoding, string Fields, string Methods = "[]")
{
    public IReadOnlyList<string> References { get; init; } = [];
}

internal sealed record SeedSetup(string StarterCode = "def solve(): pass")
{
    public string TestType { get; init; } = "function";

    public string? EntryPoint { get; init; } = "solve";

    public string? Signature { get; init; } = """{"parameters":[],"returnType":"integer"}""";

    public IReadOnlyList<SeedCustomType> Types { get; init; } = [];

    public short? TypeSourceLanguageId { get; init; }

    public IReadOnlyList<SeedTestCase> TestCases { get; init; } = [];

    public IReadOnlyList<Guid>? SuiteIds { get; init; }
}

internal static class ProblemSetupDatabase
{
    public const short JavaScript = 1;
    public const short Python = 3;
    public const short CSharp = 5;

    public static async Task<Guid> PublishAsync(
        PostgresFixture postgres,
        Guid problemId,
        short languageId,
        string languageVersion,
        SeedSetup setup,
        CancellationToken cancellationToken
    )
    {
        Guid id = Guid.CreateVersion7();

        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            update problem_setups s
            set superseded_at = now()
            from problem_versions v
            where v.id = s.problem_version_id
              and v.problem_id = @problemId
              and v.superseded_at is null
              and s.language_id = @languageId
              and s.language_version = @languageVersion
              and s.superseded_at is null
            """,
            new
            {
                problemId,
                languageId,
                languageVersion,
            }
        );

        Guid? signatureId = setup.Signature is null ? null : await InsertSignatureAsync(connection, setup);

        await connection.ExecuteAsync(
            """
            insert into problem_setups (
                id, problem_version_id, language_id, language_version, version_number,
                test_type, code_signature_id, entry_point, starter_code
            )
            select
                @id,
                v.id,
                @languageId,
                @languageVersion,
                (
                    select coalesce(max(s.version_number), 0) + 1
                    from problem_setups s
                    where s.problem_version_id = v.id
                      and s.language_id = @languageId
                      and s.language_version = @languageVersion
                ),
                @testType,
                @signatureId,
                @entryPoint,
                @starterCode
            from problem_versions v
            where v.problem_id = @problemId
              and v.superseded_at is null
            """,
            new
            {
                id,
                problemId,
                languageId,
                languageVersion,
                setup.TestType,
                signatureId,
                setup.EntryPoint,
                setup.StarterCode,
            }
        );

        var suiteIds = setup.SuiteIds
            ?? [await InsertSuiteAsync(postgres, setup.TestType, cancellationToken, [.. setup.TestCases])];

        foreach ((int index, Guid suiteId) in suiteIds.Index())
            await connection.ExecuteAsync(
                """
                insert into problem_setup_test_suites (problem_setup_id, test_suite_id, test_type, position)
                values (@id, @suiteId, @testType, @position)
                """,
                new
                {
                    id,
                    suiteId,
                    setup.TestType,
                    position = index + 1,
                }
            );

        if (setup.TypeSourceLanguageId is { } sourceLanguageId)
            await LinkTypeSourceAsync(connection, id, sourceLanguageId);

        await transaction.CommitAsync(cancellationToken);

        return id;
    }

    public static async Task<Guid> InsertSuiteAsync(
        PostgresFixture postgres,
        string testType,
        CancellationToken cancellationToken,
        params SeedTestCase[] testCases
    )
    {
        Guid suiteId = Guid.CreateVersion7();

        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            insert into test_suites (id, name, test_type)
            values (@suiteId, 'Suite', @testType)
            """,
            new { suiteId, testType }
        );

        foreach ((int index, SeedTestCase testCase) in testCases.Index())
            await connection.ExecuteAsync(
                """
                insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output)
                values (@id, @suiteId, @testType, @position, @name, @isSample, @input::jsonb, @expectedOutput::jsonb)
                """,
                new
                {
                    id = Guid.CreateVersion7(),
                    suiteId,
                    testType,
                    position = index + 1,
                    name = $"Case {index + 1}",
                    testCase.IsSample,
                    testCase.Input,
                    testCase.ExpectedOutput,
                }
            );

        await transaction.CommitAsync(cancellationToken);

        return suiteId;
    }

    public static async Task ExecuteAsync(
        PostgresFixture postgres,
        string sql,
        Guid setupId,
        CancellationToken cancellationToken
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using NpgsqlCommand command = new(sql, connection);
        command.Parameters.AddWithValue("setup", setupId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task LinkTypeSourceAsync(NpgsqlConnection connection, Guid setupId, short sourceLanguageId)
    {
        await connection.ExecuteAsync(
            """
            with source as (
                insert into custom_type_sources (id, custom_type_id, language_id, source_code)
                select @sourceId, cst.custom_type_id, @sourceLanguageId, 'top secret'
                from problem_setups s
                join code_signature_types cst on cst.code_signature_id = s.code_signature_id
                where s.id = @setupId
                returning id, custom_type_id
            )
            insert into problem_setup_type_sources (
                problem_setup_id, custom_type_id, language_id, custom_type_source_id
            )
            select s.id, source.custom_type_id, s.language_id, source.id
            from source
            cross join problem_setups s
            where s.id = @setupId
            """,
            new
            {
                setupId,
                sourceId = Guid.CreateVersion7(),
                sourceLanguageId,
            }
        );
    }

    private static async Task<Guid> InsertSignatureAsync(NpgsqlConnection connection, SeedSetup setup)
    {
        Guid signatureId = Guid.CreateVersion7();

        await connection.ExecuteAsync(
            """
            insert into code_signatures (id, test_type, definition)
            values (@signatureId, @testType, @signature::jsonb)
            """,
            new
            {
                signatureId,
                setup.TestType,
                setup.Signature,
            }
        );

        foreach (SeedCustomType type in setup.Types)
            await connection.ExecuteAsync(
                """
                with inserted as (
                    insert into custom_types (id, name, description, encoding, fields, methods)
                    values (@typeId, @name, 'A test type.', @encoding, @fields::jsonb, @methods::jsonb)
                    returning id, name
                )
                insert into code_signature_types (code_signature_id, name, custom_type_id)
                select @signatureId, name, id
                from inserted
                """,
                new
                {
                    typeId = Guid.CreateVersion7(),
                    signatureId,
                    type.Name,
                    type.Encoding,
                    type.Fields,
                    type.Methods,
                }
            );

        foreach (SeedCustomType type in setup.Types)
            await connection.ExecuteAsync(
                """
                insert into custom_type_references (custom_type_id, name, referenced_type_id)
                select owner.custom_type_id, referenced.name, referenced.custom_type_id
                from code_signature_types owner
                join code_signature_types referenced on referenced.code_signature_id = owner.code_signature_id
                where owner.code_signature_id = @signatureId
                  and owner.name = @name
                  and referenced.name = any(@references)
                """,
                new
                {
                    signatureId,
                    type.Name,
                    references = type.References.ToArray(),
                }
            );

        return signatureId;
    }

    public static async Task RetireLanguageVersionAsync(
        PostgresFixture postgres,
        short languageId,
        string version,
        CancellationToken cancellationToken
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            insert into language_versions (language_id, version, is_active)
            values (@languageId, @version, false)
            on conflict (language_id, version) do update
            set is_active = false;

            insert into execution_runtimes (
                engine, language_id, language_version, engine_runtime, cpu_time_limit_ms, memory_limit_kb
            )
            values ('judge0', @languageId, @version, '1', 5000, 256000)
            on conflict do nothing
            """,
            new { languageId, version }
        );
    }

    public static async Task ExecuteAsync(PostgresFixture postgres, string sql, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = new(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
