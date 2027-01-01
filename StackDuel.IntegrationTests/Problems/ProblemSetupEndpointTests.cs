using System.Net;
using Npgsql;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;

namespace StackDuel.IntegrationTests.Problems;

[Collection(IntegrationTestCollection.Name)]
public sealed class ProblemSetupEndpointTests(PostgresFixture postgres) : IDisposable
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;
    private static readonly SeedSetup Starter = new();
    private static readonly SeedSetup Stdio = new("text = input()")
    {
        TestType = "stdio",
        EntryPoint = null,
        Signature = null,
    };

    private static readonly SeedSetup Class = new("class Cache: pass")
    {
        TestType = "class",
        EntryPoint = "Cache",
        Signature = """
            {
                "parameters": [{"name": "capacity", "type": "integer"}],
                "methods": [
                    {"name": "get", "parameters": [{"name": "key", "type": "integer"}], "returnType": "integer"}
                ]
            }
            """,
    };

    private static readonly SeedCustomType Employee = new(
        "Employee",
        "Properties",
        """[{"name": "salary", "type": "integer"}]""",
        """[{"name": "totalSalary", "parameters": [], "returnType": "integer"}]"""
    );

    private static readonly SeedSetup Computed = new()
    {
        Types = [Employee],
        TypeSourceLanguageId = ProblemSetupDatabase.Python,
        TestCases = [new("[]", "1")],
    };

    private static readonly SeedSetup Nested = new()
    {
        Types =
        [
            new("Shape", "Properties", """[{"name": "at", "type": "Point"}]""") { References = ["Point"] },
            new("Point", "Properties", """[{"name": "x", "type": "integer"}]"""),
        ],
    };

    private const string InSignature = """
         in (
            select cst.custom_type_id
            from code_signature_types cst
            join problem_setups s on s.code_signature_id = cst.code_signature_id
            where s.id = @setup
        )
        """;

    private const string Suites =
        " (select test_suite_id from problem_setup_test_suites where problem_setup_id = @setup)";

    private const string InSuite = " where test_suite_id in" + Suites;

    private const string InTypes =
        " in (select custom_type_id from problem_setup_type_sources where problem_setup_id = @setup)";

    private readonly ApiFactory _factory = new(postgres);

    [Fact]
    public async Task DescribesFunctionTests_ButNeverHiddenOnes()
    {
        Guid problem = await InsertProblemAsync("Setup Function");
        Guid setup = await PublishAsync(
            problem,
            "3.15",
            new SeedSetup("def two_sum(nums, target): pass")
            {
                EntryPoint = "two_sum",
                Signature = """
                {
                    "parameters": [{"name": "nums", "type": "integer[]"}, {"name": "target", "type": "integer"}],
                    "returnType": "integer[]"
                }
                """,
                TestCases = [new("[[2, 7], 9]", "[0, 1]"), new("[[98765], 1]", "[]", IsSample: false)],
            }
        );
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync($"/api/v1/problems/SETUP-function/setups/{setup}", Token);
        var detail = await response.Content.ReadFromJsonAsync<ProblemSetupDetail>(Token);

        Assert.Equal(setup, detail!.Id);
        Assert.Equal("python", detail.Language);
        Assert.Equal("3.15", detail.LanguageVersion);
        Assert.Equal(1, detail.VersionNumber);
        Assert.Equal("def two_sum(nums, target): pass", detail.StarterCode);
        Assert.Equal(TestType.Function, detail.TestType);
        Assert.Equal("two_sum", detail.EntryPoint);
        Assert.Equal(
            [new TypedName("nums", "integer[]"), new TypedName("target", "integer")],
            detail.Signature!.Parameters
        );
        Assert.Equal("integer[]", detail.Signature.ReturnType);
        SampleTestCase sample = Assert.Single(detail.SampleTestCases);
        Assert.Equal("[[2,7],9]", sample.Input.GetRawText());
        Assert.Equal("[0,1]", sample.ExpectedOutput.GetRawText());
        Assert.DoesNotContain("98765", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DescribesCustomTypes_AndHowTheirValuesAreWritten()
    {
        Guid problem = await InsertProblemAsync("Setup Custom Types");
        Guid setup = await PublishAsync(
            problem,
            "3.15",
            Starter with
            {
                Types =
                [
                    new(
                        "ListNode",
                        "LinkedList",
                        """[{"name": "val", "type": "Point"}, {"name": "next", "type": "ListNode?"}]"""
                    )
                    {
                        References = ["Point"],
                    },
                    new(
                        "Point",
                        "Properties",
                        """[{"name": "x", "type": "integer"}, {"name": "y", "type": "integer"}]"""
                    ),
                ],
                Signature = """
                {"parameters": [{"name": "heads", "type": "ListNode?[]"}], "returnType": "Point"}
                """,
                TestCases = [new("""[[[{"x": 1, "y": 2}], []]]""", """{"x": 1, "y": 2}""")],
            }
        );
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemSetupDetail>(
            $"/api/v1/problems/setup-custom-types/setups/{setup}",
            Token
        );

        Assert.Equal(["ListNode", "Point"], detail!.Signature!.Types.Select(type => type.Name));
        Assert.Equal(
            [ValueEncoding.LinkedList, ValueEncoding.Properties],
            detail.Signature.Types.Select(type => type.Encoding)
        );
        Assert.Equal(
            [new TypedName("val", "Point"), new TypedName("next", "ListNode?")],
            detail.Signature.Types[0].Fields
        );
        Assert.Equal([new TypedName("heads", "ListNode?[]")], detail.Signature.Parameters);
        Assert.StartsWith("class ListNode:", detail.ProvidedCode, StringComparison.Ordinal);
        Assert.Contains("class Point:", detail.ProvidedCode, StringComparison.Ordinal);
        Assert.Equal("""[[[{"x":1,"y":2}],[]]]""", Assert.Single(detail.SampleTestCases).Input.GetRawText());
    }

    [Fact]
    public async Task SharesASuiteBetweenLanguages_AndAddsExtrasForOne()
    {
        Guid shared = await ProblemSetupDatabase.InsertSuiteAsync(
            postgres,
            "function",
            Token,
            new SeedTestCase("[]", "1"),
            new SeedTestCase("[]", "2")
        );
        Guid extras = await ProblemSetupDatabase.InsertSuiteAsync(
            postgres,
            "function",
            Token,
            new SeedTestCase("[]", "3")
        );
        Guid problem = await InsertProblemAsync("Setup Shared Suite");
        Guid extended = await PublishAsync(problem, "3.15", Starter with { SuiteIds = [shared, extras] });
        Guid basic = await PublishAsync(problem, "3.14", Starter with { SuiteIds = [shared] });
        using var client = _factory.AnonymousClient();

        Assert.Equal(["1", "2", "3"], await ExpectedOutputsAsync(client, extended));
        Assert.Equal(["1", "2"], await ExpectedOutputsAsync(client, basic));
    }

    [Fact]
    public async Task RefusesASuiteOfAnotherTestType()
    {
        Guid stdio = await ProblemSetupDatabase.InsertSuiteAsync(postgres, "stdio", Token);
        Guid problem = await InsertProblemAsync("Setup Wrong Suite");

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            PublishAsync(problem, "3.15", Starter with { SuiteIds = [stdio] })
        );

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, exception.SqlState);
    }

    [Fact]
    public async Task DescribesClassTests_AsCallsOnOneObject()
    {
        Guid problem = await InsertProblemAsync("Setup Class");
        Guid setup = await PublishAsync(
            problem,
            "3.15",
            Class with
            {
                TestCases = [new("""{"arguments": [2], "calls": [{"method": "get", "arguments": [1]}]}""", "[-1]")],
            }
        );
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemSetupDetail>(
            $"/api/v1/problems/setup-class/setups/{setup}",
            Token
        );

        Assert.Equal(TestType.Class, detail!.TestType);
        Assert.Equal("Cache", detail.EntryPoint);
        Assert.Null(detail.Signature!.ReturnType);
        MethodSignature method = Assert.Single(detail.Signature.Methods!);
        Assert.Equal("get", method.Name);
        Assert.Equal("integer", method.ReturnType);
        SampleTestCase sample = Assert.Single(detail.SampleTestCases);
        Assert.Equal("get", sample.Input.GetProperty("calls")[0].GetProperty("method").GetString());
        Assert.Equal("[-1]", sample.ExpectedOutput.GetRawText());
    }

    [Fact]
    public async Task DescribesStdioTests_AsText()
    {
        Guid problem = await InsertProblemAsync("Setup Stdio");
        Guid setup = await PublishAsync(problem, "3.15", Stdio with { TestCases = [new("\"2 3\\n\"", "\"5\\n\"")] });
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemSetupDetail>(
            $"/api/v1/problems/setup-stdio/setups/{setup}",
            Token
        );

        Assert.Equal(TestType.Stdio, detail!.TestType);
        Assert.Null(detail.EntryPoint);
        Assert.Null(detail.Signature);
        Assert.Null(detail.ProvidedCode);
        SampleTestCase sample = Assert.Single(detail.SampleTestCases);
        Assert.Equal("2 3\n", sample.Input.GetString());
        Assert.Equal("5\n", sample.ExpectedOutput.GetString());
    }

    [Fact]
    public async Task ListsTheNewestSetup_AndKeepsTheOldOneUnchanged()
    {
        Guid problem = await InsertProblemAsync("Setup Changed");
        Guid original = await PublishAsync(problem, "3.14", Starter);
        Guid changed = await PublishAsync(problem, "3.14", Starter with { StarterCode = "changed" });
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/setup-changed", Token);
        var before = await GetSetupAsync(client, "setup-changed", original);
        var after = await GetSetupAsync(client, "setup-changed", changed);

        Assert.Equal(changed, Assert.Single(detail!.Setups).Id);
        Assert.Equal((1, Starter.StarterCode), (before.VersionNumber, before.StarterCode));
        Assert.Equal((2, "changed"), (after.VersionNumber, after.StarterCode));
    }

    [Fact]
    public async Task ShowsTheInterfaceOfAType_ButNeverItsSource()
    {
        Guid problem = await InsertProblemAsync("Setup Interface");
        Guid setup = await PublishAsync(problem, "3.15", Computed);
        using var client = _factory.AnonymousClient();

        string body = await client.GetStringAsync($"/api/v1/problems/setup-interface/setups/{setup}", Token);
        var detail = await GetSetupAsync(client, "setup-interface", setup);

        Assert.Equal("totalSalary", Assert.Single(Assert.Single(detail.Signature!.Types).Methods).Name);
        Assert.Contains("def total_salary(self) -> int: ...", detail.ProvidedCode, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{}", "[]")]
    [InlineData("[1]", "[]")]
    [InlineData("""[{"name": "size"}]""", "[]")]
    [InlineData("""[{"type": "integer"}]""", "[]")]
    [InlineData("""[{"name": "not a name", "type": "integer"}]""", "[]")]
    [InlineData("""[{"name": "size", "type": 1}]""", "[]")]
    [InlineData("""[{"name": "size", "type": "integer", "Type": 1}]""", "[]")]
    [InlineData("[]", "{}")]
    [InlineData("[]", "[null]")]
    [InlineData("[]", """[{"name": "size", "returnType": "integer"}]""")]
    [InlineData("[]", """[{"name": "size", "parameters": []}]""")]
    [InlineData("[]", """[{"parameters": [], "returnType": "integer"}]""")]
    [InlineData("[]", """[{"name": "size", "parameters": [{"name": "at"}], "returnType": "integer"}]""")]
    public async Task RefusesMalformedCustomTypes(string fields, string methods) =>
        await AssertMalformedAsync(Starter with { Types = [new("Shape", "Properties", fields, methods)] });

    [Theory]
    [InlineData("function", "[]")]
    [InlineData("function", """{"parameters": []}""")]
    [InlineData("function", """{"returnType": "integer"}""")]
    [InlineData("function", """{"parameters": [{"name": "at"}], "returnType": "integer"}""")]
    [InlineData("function", """{"parameters": [], "returnType": "integer", "methods": [1]}""")]
    [InlineData("class", """{"parameters": []}""")]
    [InlineData("class", """{"parameters": [], "methods": [{"name": "size", "returnType": "integer"}]}""")]
    [InlineData("class", """{"parameters": [], "methods": [], "returnType": 1}""")]
    public async Task RefusesMalformedSignatures(string testType, string signature) =>
        await AssertMalformedAsync(Starter with { TestType = testType, Signature = signature });

    [Theory]
    [InlineData("""[{"name": "nodeID", "type": "integer"}, {"name": "nodeId", "type": "integer"}]""", "[]")]
    [InlineData("""[{"name": "node_id", "type": "integer"}, {"name": "nodeId", "type": "integer"}]""", "[]")]
    [InlineData("""[{"name": "size", "type": "integer"}, {"name": "size", "type": "integer"}]""", "[]")]
    [InlineData(
        "[]",
        """[{"name": "parseURL", "parameters": [], "returnType": "integer"}, {"name": "parseUrl", "parameters": [], "returnType": "integer"}]"""
    )]
    [InlineData(
        "[]",
        """[{"name": "find", "parameters": [{"name": "nodeID", "type": "integer"}, {"name": "nodeId", "type": "integer"}], "returnType": "integer"}]"""
    )]
    [InlineData(
        """[{"name": "size", "type": "integer"}]""",
        """[{"name": "size", "parameters": [], "returnType": "integer"}]"""
    )]
    public async Task RefusesCustomTypesWithNamesThatCollide(string fields, string methods) =>
        await AssertMalformedAsync(Starter with { Types = [new("Shape", "Properties", fields, methods)] });

    [Theory]
    [InlineData(
        "function",
        """{"parameters": [{"name": "nodeID", "type": "integer"}, {"name": "nodeId", "type": "integer"}], "returnType": "integer"}"""
    )]
    [InlineData(
        "class",
        """{"parameters": [{"name": "nodeID", "type": "integer"}, {"name": "nodeId", "type": "integer"}], "methods": []}"""
    )]
    [InlineData(
        "class",
        """{"parameters": [], "methods": [{"name": "parseURL", "parameters": [], "returnType": "integer"}, {"name": "parseUrl", "parameters": [], "returnType": "integer"}]}"""
    )]
    public async Task RefusesSignaturesWithNamesThatCollide(string testType, string signature) =>
        await AssertMalformedAsync(Starter with { TestType = testType, Signature = signature });

    [Theory]
    [InlineData("[1]")]
    [InlineData("[null]")]
    [InlineData("""[{"method": "add"}]""")]
    [InlineData("""[{"arguments": []}]""")]
    [InlineData("""[{"method": "add", "arguments": 1}]""")]
    [InlineData("""[{"method": "not a name", "arguments": []}]""")]
    [InlineData("""[{"method": "add", "arguments": [], "extra": 1}]""")]
    public async Task RefusesMalformedCalls(string calls) =>
        await AssertMalformedAsync(
            Starter with
            {
                TestType = "class",
                Signature = """{"parameters": [], "methods": []}""",
                TestCases = [new($$"""{"arguments": [], "calls": {{calls}}}""", "[]")],
            }
        );

    [Theory]
    [InlineData("Point")]
    [InlineData("Point?[]")]
    [InlineData("intger")]
    public async Task RefusesASignatureUsingATypeItIsNotLinkedTo(string type)
    {
        string signature = $$"""{"parameters": [{"name": "value", "type": "{{type}}"}], "returnType": "integer"}""";

        await AssertUnlinkedTypeAsync(Starter with { Signature = signature });
    }

    [Theory]
    [InlineData("""[{"name": "at", "type": "Point[]"}]""", "[]")]
    [InlineData("[]", """[{"name": "at", "parameters": [], "returnType": "Point?"}]""")]
    [InlineData("[]", """[{"name": "move", "parameters": [{"name": "to", "type": "Point"}], "returnType": "void"}]""")]
    public async Task RefusesACustomTypeUsingATypeItIsNotLinkedTo(string fields, string methods) =>
        await AssertUnlinkedTypeAsync(
            Starter with
            {
                Types = [new("Shape", "Properties", fields, methods)],
                TypeSourceLanguageId = ProblemSetupDatabase.Python,
            }
        );

    [Fact]
    public async Task RefusesASignatureLinkedToADifferentTypeOfTheSameName()
    {
        Guid problem = await InsertProblemAsync("Setup Same Name");
        Guid setup = await PublishAsync(problem, "3.15", Nested);

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            ProblemSetupDatabase.ExecuteAsync(
                postgres,
                """
                with point as (
                    insert into custom_types (id, name, description, encoding, fields)
                    values (uuidv7(), 'Point', 'Another point.', 'Properties', '[]')
                    returning id, name
                ), signature as (
                    insert into code_signatures (id, test_type, definition)
                    values (uuidv7(), 'function', '{"parameters": [], "returnType": "Shape"}')
                    returning id
                )
                insert into code_signature_types (code_signature_id, name, custom_type_id)
                select signature.id, point.name, point.id
                from signature
                cross join point
                union all
                select signature.id, cst.name, cst.custom_type_id
                from signature
                cross join problem_setups s
                join code_signature_types cst on cst.code_signature_id = s.code_signature_id and cst.name = 'Shape'
                where s.id = @setup
                """,
                setup,
                Token
            )
        );

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Contains("Point", exception.MessageText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("update custom_type_references set name = 'Changed' where custom_type_id" + InSignature)]
    [InlineData("delete from custom_type_references where custom_type_id" + InSignature)]
    public async Task RefusesChangesToTheTypesATypeUses(string sql)
    {
        Guid setup = await PublishAsync(await InsertProblemAsync("Setup Nested Types"), "3.15", Nested);

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            ProblemSetupDatabase.ExecuteAsync(postgres, sql, setup, Token)
        );

        Assert.Equal(PostgresErrorCodes.RestrictViolation, exception.SqlState);
    }

    [Theory]
    [InlineData(null, PostgresErrorCodes.CheckViolation)]
    [InlineData(ProblemSetupDatabase.JavaScript, PostgresErrorCodes.ForeignKeyViolation)]
    public async Task RefusesATypeWithMethods_WithoutSourceInTheSetupsLanguage(short? sourceLanguage, string expected)
    {
        Guid problem = await InsertProblemAsync("Setup Wrong Source");

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            PublishAsync(problem, "3.15", Computed with { TypeSourceLanguageId = sourceLanguage })
        );

        Assert.Equal(expected, exception.SqlState);
    }

    [Theory]
    [InlineData("update problem_setups set starter_code = 'changed' where id = @setup")]
    [InlineData("update problem_setup_test_suites set position = 9 where problem_setup_id = @setup")]
    [InlineData("update problem_setup_type_sources set custom_type_source_id = @setup where problem_setup_id = @setup")]
    [InlineData("update code_signature_types set name = 'Changed' where custom_type_id" + InTypes)]
    [InlineData("delete from problem_setup_test_suites where problem_setup_id = @setup")]
    [InlineData("delete from problem_setup_type_sources where problem_setup_id = @setup")]
    [InlineData("update test_cases set expected_output = '2'" + InSuite)]
    [InlineData("delete from test_cases" + InSuite)]
    [InlineData(
        """
        insert into test_cases (id, test_suite_id, test_type, position, name, is_sample, input, expected_output)
        select uuidv7(), test_suite_id, test_type, 99, 'Late', true, '[]', '1'
        from problem_setup_test_suites
        where problem_setup_id = @setup
        """
    )]
    [InlineData("update custom_types set methods = '[]' where id" + InTypes)]
    [InlineData("update custom_type_sources set source_code = 'changed' where custom_type_id" + InTypes)]
    [InlineData("delete from code_signature_types where custom_type_id" + InTypes)]
    [InlineData(
        """
        update code_signatures set definition = '{"parameters": [], "returnType": "string"}'
        where id = (select code_signature_id from problem_setups where id = @setup)
        """
    )]
    public async Task RefusesChangesToASavedSetup(string sql)
    {
        Guid setup = await PublishAsync(await InsertProblemAsync("Setup Locked"), "3.15", Computed);

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            ProblemSetupDatabase.ExecuteAsync(postgres, sql, setup, Token)
        );

        Assert.Equal(PostgresErrorCodes.RestrictViolation, exception.SqlState);
    }

    [Theory]
    [InlineData("update custom_types set description = 'Clearer.' where id" + InTypes)]
    [InlineData("update test_suites set name = 'Clearer' where id in" + Suites)]
    [InlineData("delete from problem_setups where id = @setup")]
    public async Task AllowsChangesThatKeepASavedSetupTheSame(string sql)
    {
        Guid setup = await PublishAsync(await InsertProblemAsync("Setup Relabelled"), "3.15", Computed);

        var exception = await Record.ExceptionAsync(() =>
            ProblemSetupDatabase.ExecuteAsync(postgres, sql, setup, Token)
        );

        Assert.Null(exception);
    }

    [Fact]
    public async Task ListsCurrentSetupsWithTheProblem_ByLanguageThenNewestVersion()
    {
        Guid problem = await InsertProblemAsync("Setup List");
        await PublishAsync(problem, "3.12", Starter);
        await PublishAsync(problem, "3.14", Starter);
        await PublishAsync(problem, "3.14", Starter);
        await PublishAsync(problem, ProblemSetupDatabase.JavaScript, "22");
        await PublishAsync(problem, ProblemSetupDatabase.CSharp, "11");
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/setup-list", Token);

        Assert.Equal(
            ["JavaScript 22", "Python 3.14", "Python 3.12"],
            detail!.Setups.Select(setup => $"{setup.LanguageName} {setup.LanguageVersion}")
        );
    }

    [Fact]
    public async Task ListsOnlyVersionsAnEngineCanRun()
    {
        Guid problem = await InsertProblemAsync("Setup Runnable");
        await PublishAsync(problem, "3.15", Starter);
        await PublishAsync(problem, "3.14", Starter);
        await PublishAsync(problem, ProblemSetupDatabase.JavaScript, "26");
        using var client = _factory.AnonymousClient();

        Assert.Equal(["3.14"], await VersionsAsync());
        await ProblemSetupDatabase.ExecuteAsync(postgres, "update execution_pipelines set is_active = false", Token);

        try
        {
            Assert.Empty(await VersionsAsync());
        }
        finally
        {
            await ProblemSetupDatabase.ExecuteAsync(postgres, "update execution_pipelines set is_active = true", Token);
        }

        async Task<IEnumerable<string>> VersionsAsync()
        {
            var detail = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/setup-runnable", Token);
            return detail!.Setups.Select(setup => setup.LanguageVersion);
        }
    }

    [Fact]
    public async Task DoesNotCarrySetupsOverFromAnOlderProblemVersion()
    {
        Guid problem = await InsertProblemAsync("Setup Older Problem");
        await PublishAsync(problem, "3.14", Starter);
        await ProblemDatabase.PublishVersionAsync(postgres, problem, Token);
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/setup-older-problem", Token);

        Assert.Equal(2, detail!.VersionNumber);
        Assert.Empty(detail.Setups);
    }

    [Fact]
    public async Task StopsListingRetiredLanguageVersions_ButStillOpensTheirSetups()
    {
        await ProblemSetupDatabase.RetireLanguageVersionAsync(postgres, ProblemSetupDatabase.Python, "3.8", Token);
        Guid problem = await InsertProblemAsync("Setup Retired");
        Guid setup = await PublishAsync(problem, "3.8", Starter);
        using var client = _factory.AnonymousClient();

        var detail = await client.GetFromJsonAsync<ProblemDetail>("/api/v1/problems/setup-retired", Token);
        string languages = await client.GetStringAsync("/api/v1/languages", Token);

        Assert.Empty(detail!.Setups);
        Assert.DoesNotContain("\"3.8\"", languages, StringComparison.Ordinal);
        Assert.Equal("3.8", (await GetSetupAsync(client, "setup-retired", setup)).LanguageVersion);
    }

    [Fact]
    public async Task ReturnsNotFound_ForAnotherProblemsSetupOrAnUnknownOne()
    {
        Guid setup = await PublishAsync(await InsertProblemAsync("Setup Owner"), "3.15", Starter);
        await InsertProblemAsync("Setup Stranger");
        using var client = _factory.AnonymousClient();

        var another = await client.GetAsync($"/api/v1/problems/setup-stranger/setups/{setup}", Token);
        var unknown = await client.GetAsync($"/api/v1/problems/setup-owner/setups/{Guid.CreateVersion7()}", Token);

        Assert.Equal(HttpStatusCode.NotFound, another.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Theory]
    [InlineData("Setup Draft", ProblemStatus.Draft, false)]
    [InlineData("Setup Archived", ProblemStatus.Archived, false)]
    [InlineData("Setup Deleted", ProblemStatus.Published, true)]
    public async Task ReturnsNotFound_WhenTheProblemIsNotVisible(string title, ProblemStatus status, bool isDeleted)
    {
        SeedProblem seed = new(title) { Status = status, IsDeleted = isDeleted };
        Guid problem = await ProblemDatabase.InsertAsync(postgres, seed, Token);
        Guid setup = await PublishAsync(problem, "3.15", Starter);
        using var client = _factory.AnonymousClient();

        var response = await client.GetAsync($"/api/v1/problems/{seed.Slug}/setups/{setup}", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("function", "\"not a list\"", "1")]
    [InlineData("class", "[]", "[]")]
    [InlineData("class", "{\"arguments\": [], \"calls\": []}", "1")]
    [InlineData("stdio", "[1, 2]", "\"3\"")]
    [InlineData("stdio", "\"1 2\"", "3")]
    public async Task RefusesTestCasesThatDoNotMatchTheTestType(string testType, string input, string expected)
    {
        Guid problem = await InsertProblemAsync("Setup Bad Case");
        SeedSetup setup = testType switch
        {
            "stdio" => Stdio,
            "class" => Class,
            _ => Starter,
        };

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            PublishAsync(problem, "3.15", setup with { TestCases = [new(input, expected)] })
        );

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
    }

    public void Dispose() => _factory.Dispose();

    private async Task AssertMalformedAsync(SeedSetup setup)
    {
        Guid problem = await InsertProblemAsync("Setup Malformed");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => PublishAsync(problem, "3.15", setup));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.NotNull(exception.ConstraintName);
    }

    private async Task AssertUnlinkedTypeAsync(SeedSetup setup)
    {
        Guid problem = await InsertProblemAsync("Setup Unlinked Type");

        var exception = await Assert.ThrowsAsync<PostgresException>(() => PublishAsync(problem, "3.15", setup));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Contains("not linked", exception.MessageText, StringComparison.Ordinal);
    }

    private static async Task<ProblemSetupDetail> GetSetupAsync(HttpClient client, string slug, Guid setup) =>
        (await client.GetFromJsonAsync<ProblemSetupDetail>($"/api/v1/problems/{slug}/setups/{setup}", Token))!;

    private static async Task<IEnumerable<string>> ExpectedOutputsAsync(HttpClient client, Guid setup) =>
        (await GetSetupAsync(client, "setup-shared-suite", setup)).SampleTestCases.Select(testCase =>
            testCase.ExpectedOutput.GetRawText()
        );

    private Task<Guid> InsertProblemAsync(string title) =>
        ProblemDatabase.InsertAsync(postgres, new SeedProblem(title), Token);

    private Task<Guid> PublishAsync(Guid problem, string version, SeedSetup setup) =>
        ProblemSetupDatabase.PublishAsync(postgres, problem, ProblemSetupDatabase.Python, version, setup, Token);

    private Task<Guid> PublishAsync(Guid problem, short language, string version) =>
        ProblemSetupDatabase.PublishAsync(postgres, problem, language, version, Starter, Token);
}
