using System.Net;
using System.Threading.Channels;
using Dapper;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Npgsql;
using StackDuel.IntegrationTests.Problems;
using StackDuel.Server.Features.Execution.Processing;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Submissions.Messages;
using StackDuel.Server.Features.Submissions.Realtime;
using StackDuel.Server.Features.Users.Contracts;

namespace StackDuel.IntegrationTests.Submissions;

[Collection(IntegrationTestCollection.Name)]
public sealed class SubmissionEndpointTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Slug = "submission-problem";
    private const string Runnable = "3.14";

    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    private static readonly SeedSetup Doubler = new()
    {
        EntryPoint = "double",
        Signature = """{"parameters": [{"name": "value", "type": "integer"}], "returnType": "integer"}""",
        TestCases = [new("[1]", "2"), new("[48151623]", "96303246", IsSample: false)],
    };

    private static readonly SeedSetup Printer = new()
    {
        TestType = "stdio",
        EntryPoint = null,
        Signature = null,
        TestCases = [new("\"2 3\\n\"", "\"5\\n\"")],
    };

    private readonly ApiFactory _factory = new(postgres);
    private readonly string _sub = $"auth0|{Guid.NewGuid():N}";

    public async ValueTask InitializeAsync()
    {
        await ExecuteAsync("delete from submissions");
        using var client = _factory.ClientFor(_sub);
        var response = await client.PutAsJsonAsync(
            "/api/v1/me",
            new UpsertMyProfileRequest($"p{Guid.NewGuid():N}"[..20], null, null),
            Token
        );
        response.EnsureSuccessStatusCode();
    }

    public async ValueTask DisposeAsync()
    {
        await ExecuteAsync("delete from submissions");
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task ACorrectSubmission_IsAccepted()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, run.Stdin == "[1]" ? "2" : "96303246", "hello");

        SubmissionDetail queued = await CreateAsync(setup, SubmissionKind.Submit);
        Assert.Equal(SubmissionStatus.Queued, queued.Status);
        Assert.Equal(2, queued.TestCount);

        await ProcessAsync();
        SubmissionDetail done = await ReadAsync(queued.Id);

        Assert.Equal(SubmissionStatus.Accepted, done.Status);
        Assert.Equal((2, 25, 3200), (done.PassedCount, done.RuntimeMs, done.MemoryKb));
        Assert.Equal("2", done.Results[0].Output.ActualOutput);
        Assert.Equal("hello\n", done.Results[0].Output.Stdout);
        Assert.All(_factory.Judge0.Runs, run => Assert.Equal(113, run.LanguageId));
        Assert.All(_factory.Judge0.Requests, request =>
            Assert.StartsWith(
                "https://judge0.test/api/submissions/batch?",
                request.RequestUri!.ToString(),
                StringComparison.Ordinal
            )
        );
    }

    [Fact]
    public async Task AWrongSubmission_ShowsWhatTheHiddenTestExpected()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "2", "checking");

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Submit);
        SubmissionTestResult hidden = done.Results[1];

        Assert.Equal((SubmissionStatus.WrongAnswer, TestStatus.WrongAnswer), (done.Status, hidden.Status));
        Assert.Equal("[48151623]", hidden.Output.Input.GetRawText());
        Assert.Equal("96303246", hidden.Output.ExpectedOutput.GetRawText());
        Assert.Equal(("2", "checking\n"), (hidden.Output.ActualOutput, hidden.Output.Stdout));
    }

    [Fact]
    public async Task ARun_UsesOnlyTheSampleTests()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "3");

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Run);

        Assert.Equal(SubmissionStatus.WrongAnswer, done.Status);
        Assert.Equal("3", Assert.Single(done.Results).Output.ActualOutput);
        Assert.Single(_factory.Judge0.Runs);
    }

    [Fact]
    public async Task ATextProblem_SendsTheCodeAndInputAsTheyAre()
    {
        Guid setup = await PublishAsync(Printer);
        _factory.Judge0.Run = _ => new FakeResult(Stdout: "5");

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Submit, "print(5)");

        Assert.Equal(SubmissionStatus.Accepted, done.Status);
        FakeRun run = Assert.Single(_factory.Judge0.Runs);
        Assert.Equal(("print(5)", "2 3\n"), (run.SourceCode, run.Stdin));
    }

    [Theory]
    [InlineData(5, SubmissionStatus.TimeLimitExceeded)]
    [InlineData(6, SubmissionStatus.CompileError)]
    [InlineData(11, SubmissionStatus.RuntimeError)]
    [InlineData(3, SubmissionStatus.RuntimeError)]
    public async Task ReportsWhyTheCodeDidNotFinish(int judge0Status, SubmissionStatus expected)
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = _ => new FakeResult(judge0Status, Stderr: "line\0 1") { CompileOutput = "details" };

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Run);

        Assert.Equal(expected, done.Status);
        Assert.Equal("details", done.CompileOutput);
        Assert.Equal("line 1", done.Results[0].Output.Stderr);
    }

    [Fact]
    public async Task ASlowRun_IsCheckedAgain_WithoutUsingUpAttempts()
    {
        Guid setup = await PublishAsync(Doubler);
        int checks = 0;
        _factory.Judge0.Run = run => ++checks <= 8 ? new FakeResult(2) : Returns(run, "2");

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Run);

        Assert.Equal(SubmissionStatus.Accepted, done.Status);
        Assert.Equal(
            ["submit 1 succeeded 0", "collect 1 succeeded 8", "evaluate 1 succeeded 0"],
            await AttemptsAsync()
        );
    }

    [Fact]
    public async Task ABusyEngine_IsRetried()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "2");
        _factory.Judge0.Failures.Enqueue(HttpStatusCode.ServiceUnavailable);

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Run);

        Assert.Equal(SubmissionStatus.Accepted, done.Status);
        Assert.Equal("submit 1 failed 0", (await AttemptsAsync())[0]);
    }

    [Fact]
    public async Task ARunTheEngineLost_IsSentAgain()
    {
        Guid setup = await PublishAsync(Doubler);
        int reads = 0;
        _factory.Judge0.Run = run => ++reads == 1 ? new FakeResult(13) : Returns(run, "2");

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Run);

        Assert.Equal(SubmissionStatus.Accepted, done.Status);
        Assert.Equal(2, _factory.Judge0.Runs.Count);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, 1)]
    [InlineData(HttpStatusCode.BadGateway, 3)]
    public async Task ABrokenEngine_FailsTheSubmission_NotThePlayer(HttpStatusCode status, int attempts)
    {
        Guid setup = await PublishAsync(Doubler);
        foreach (int _ in Enumerable.Range(0, 10))
            _factory.Judge0.Failures.Enqueue(status);

        SubmissionDetail done = await RunToEndAsync(setup, SubmissionKind.Run);

        Assert.Equal(SubmissionStatus.Failed, done.Status);
        Assert.Empty(done.Results);
        Assert.Equal(attempts, (await AttemptsAsync()).Length);
        Assert.Contains(
            "judge0 says no",
            await ScalarAsync<string>("select failure_reason from submission_jobs"),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task ACrashedWorker_IsReplacedOnceItsClaimRunsOut()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "2");
        SubmissionDetail queued = await CreateAsync(setup, SubmissionKind.Run);
        await ExecuteAsync(
            """
            insert into submission_job_attempts (job_id, step_position, attempt_number, step_type, status, started_at)
            select id, 1, 1, 'submit', 'running', now() from submission_jobs;
            update submission_jobs set claim_id = gen_random_uuid(), available_at = now() + interval '1 minute';
            """
        );

        await _factory.Bus.DeliverNextAsync(_factory.Services, Token);
        Assert.InRange(_factory.Bus.Pending.Single().Delay.TotalSeconds, 50, 60);

        await ProcessAsync();

        Assert.Equal(SubmissionStatus.Accepted, (await ReadAsync(queued.Id)).Status);
        Assert.Equal(["submit 1 abandoned 0", "submit 2 succeeded 0"], (await AttemptsAsync())[..2]);
    }

    [Fact]
    public async Task AWorkerThatLostItsClaim_ChangesNothing()
    {
        Guid setup = await PublishAsync(Doubler);
        SubmissionDetail queued = await CreateAsync(setup, SubmissionKind.Run);
        _factory.Judge0.Run = run =>
        {
            ExecuteAsync("update submission_jobs set claim_id = gen_random_uuid()").GetAwaiter().GetResult();
            return Returns(run, "2");
        };

        await _factory.Bus.DeliverNextAsync(_factory.Services, Token);

        Assert.Equal(2, await ScalarAsync<int>("select step_position::int from submission_jobs"));
        Assert.Equal(SubmissionStatus.Running, (await ReadAsync(queued.Id)).Status);
    }

    [Fact]
    public async Task RepeatedMessages_RunEachStepOnce()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "2");
        SubmissionDetail queued = await CreateAsync(setup, SubmissionKind.Run);
        var handler = _factory.Services.GetRequiredService<SubmissionMessageHandler>();

        await Task.WhenAll(
            Enumerable.Range(0, 6).Select(_ => handler.HandleAsync(new SubmissionCreatedMessage(queued.Id), Token))
        );
        await ProcessAsync();

        Assert.Equal(
            ["submit 1 succeeded 0", "collect 1 succeeded 0", "evaluate 1 succeeded 0"],
            await AttemptsAsync()
        );
        Assert.Single(_factory.Judge0.Runs);
    }

    [Fact]
    public async Task ASlowRun_WaitsBetweenChecks()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = _ => new FakeResult(2);
        await CreateAsync(setup, SubmissionKind.Run);

        await _factory.Bus.DeliverNextAsync(_factory.Services, Token);

        PublishedMessage next = Assert.Single(_factory.Bus.Pending);
        Assert.IsType<SubmissionJobContinuationMessage>(next.Message);
        Assert.Equal(TimeSpan.FromMilliseconds(300), next.Delay);
    }

    [Fact]
    public async Task WhenTheMessageCannotBeSent_NothingIsSaved()
    {
        Guid setup = await PublishAsync(Doubler);
        using var client = _factory.ClientFor(_sub);
        _factory.Bus.IsDown = true;

        var response = await PostAsync(client, setup, SubmissionKind.Run);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(0, await ScalarAsync<int>("select count(*)::int from submissions"));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(6, 0)]
    public async Task AMessageForAnUnsavedSubmission_IsTriedAgain_ThenDropped(int tries, int published)
    {
        var handler = _factory.Services.GetRequiredService<SubmissionMessageHandler>();

        await handler.HandleAsync(new SubmissionCreatedMessage(Guid.NewGuid(), tries), Token);

        Assert.Equal(published, _factory.Bus.Pending.Count);
        Assert.All(_factory.Bus.Pending, next => Assert.Equal(TimeSpan.FromSeconds(1), next.Delay));
    }

    [Fact]
    public async Task ADatabaseError_IsTriedAgainLater()
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "2");
        SubmissionDetail queued = await CreateAsync(setup, SubmissionKind.Run);
        await ExecuteAsync("alter table submission_jobs rename to submission_jobs_offline");

        try
        {
            await _factory.Bus.DeliverNextAsync(_factory.Services, Token);
        }
        finally
        {
            await ExecuteAsync("alter table submission_jobs_offline rename to submission_jobs");
        }

        PublishedMessage next = Assert.Single(_factory.Bus.Pending);
        Assert.Equal((1, TimeSpan.FromSeconds(1)), (((ISubmissionMessage)next.Message).Tries, next.Delay));
        await ProcessAsync();
        Assert.Equal(SubmissionStatus.Accepted, (await ReadAsync(queued.Id)).Status);
    }

    [Theory]
    [InlineData("3.15", HttpStatusCode.ServiceUnavailable)]
    [InlineData(Runnable, HttpStatusCode.Created)]
    public async Task OnlyAcceptsVersionsAnEngineCanRun(string version, HttpStatusCode expected)
    {
        Guid setup = await PublishAsync(Doubler, version);
        using var client = _factory.ClientFor(_sub);

        Assert.Equal(expected, (await PostAsync(client, setup, SubmissionKind.Run)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a\0b")]
    public async Task RefusesUnusableCode(string code)
    {
        Guid setup = await PublishAsync(Doubler);
        using var client = _factory.ClientFor(_sub);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, setup, SubmissionKind.Run, code)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await PostAsync(client, setup, SubmissionKind.Run, new string('é', 32769))).StatusCode
        );
    }

    [Fact]
    public async Task LimitsUnfinishedSubmissions()
    {
        Guid setup = await PublishAsync(Doubler);
        using var client = _factory.ClientFor(_sub);

        var statuses = await Task.WhenAll(
            Enumerable.Range(0, 5).Select(async _ => (await PostAsync(client, setup, SubmissionKind.Run)).StatusCode)
        );

        Assert.Equal(3, statuses.Count(status => status == HttpStatusCode.Created));
        Assert.Equal(2, statuses.Count(status => status == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task SubmissionsArePrivate()
    {
        Guid setup = await PublishAsync(Doubler);
        SubmissionDetail submission = await CreateAsync(setup, SubmissionKind.Run);
        using var stranger = _factory.ClientFor("auth0|stranger");
        using var anonymous = _factory.AnonymousClient();
        string url = $"/api/v1/submissions/{submission.Id}";

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(url, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(anonymous, setup, SubmissionKind.Run)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(stranger, setup, SubmissionKind.Run)).StatusCode);
    }

    [Theory]
    [InlineData(true, SubmissionStatus.Accepted)]
    [InlineData(false, SubmissionStatus.Failed)]
    public async Task WatchingASubmission_ReportsWhenItStartsAndHowItEnds(bool engineWorks, SubmissionStatus expected)
    {
        Guid setup = await PublishAsync(Doubler);
        _factory.Judge0.Run = run => Returns(run, "2");
        if (!engineWorks)
            _factory.Judge0.Failures.Enqueue(HttpStatusCode.Unauthorized);

        SubmissionDetail watched = await CreateAsync(setup, SubmissionKind.Run);
        await using HubConnection connection = await ConnectAsync(_sub);
        var changes = Channel.CreateUnbounded<SubmissionChange>();
        connection.On<SubmissionChange>(SubmissionNotifier.SubmissionChanged, change =>
            changes.Writer.TryWrite(change)
        );
        await connection.InvokeAsync(nameof(LiveHub.WatchSubmission), watched.Id, Token);
        await CreateAsync(setup, SubmissionKind.Run);
        await ProcessAsync();

        Assert.Equal(new SubmissionChange(watched.Id, SubmissionStatus.Running), await NextAsync());
        Assert.Equal(new SubmissionChange(watched.Id, expected), await NextAsync());
        Assert.Equal(expected, (await ReadAsync(watched.Id)).Status);
        Assert.False(changes.Reader.TryRead(out _));

        async Task<SubmissionChange> NextAsync() =>
            await changes.Reader.ReadAsync(Token).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    [Fact]
    public async Task OnlyTheOwnerCanWatchASubmission()
    {
        Guid setup = await PublishAsync(Doubler);
        SubmissionDetail submission = await CreateAsync(setup, SubmissionKind.Run);
        await using HubConnection stranger = await ConnectAsync("auth0|stranger");

        await Assert.ThrowsAsync<HubException>(() =>
            stranger.InvokeAsync(nameof(LiveHub.WatchSubmission), submission.Id, Token)
        );
        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(null));
    }

    [Fact]
    public async Task NeedsThePermissionToSubmit()
    {
        Guid setup = await PublishAsync(Doubler);
        using var client = _factory.ClientFor(_sub);
        await ExecuteAsync(
            "create table held_permissions as select * from role_permissions; delete from role_permissions"
        );

        try
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, setup, SubmissionKind.Run)).StatusCode);
        }
        finally
        {
            await ExecuteAsync(
                "insert into role_permissions select * from held_permissions; drop table held_permissions"
            );
        }
    }

    private static FakeResult Returns(FakeRun run, string json, string? log = null) =>
        new(Stdout: $"{(log is null ? "" : $"{log}\n")}\n{run.Marker}{json}\n");

    private async Task<Guid> PublishAsync(SeedSetup setup, string version = Runnable)
    {
        Guid problem = await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Submission Problem"), Token);

        return await ProblemSetupDatabase.PublishAsync(
            postgres,
            problem,
            ProblemSetupDatabase.Python,
            version,
            setup,
            Token
        );
    }

    private async Task<HubConnection> ConnectAsync(string? sub)
    {
        HubConnection connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, LiveHub.Path), HttpTransportType.WebSockets, options =>
            {
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var client = _factory.Server.CreateWebSocketClient();
                    if (sub is not null)
                        client.ConfigureRequest = request =>
                            request.Headers.Authorization = $"{TestAuthenticationHandler.SchemeName} {sub}";

                    return await client.ConnectAsync(context.Uri, cancellationToken);
                };
            })
            .Build();

        await connection.StartAsync(Token);
        return connection;
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        Guid setup,
        SubmissionKind kind,
        string code = "def double(value): return value * 2"
    ) =>
        client.PostAsJsonAsync(
            $"/api/v1/problems/{Slug}/setups/{setup}/submissions",
            new CreateSubmissionRequest(kind, code),
            Token
        );

    private async Task<SubmissionDetail> CreateAsync(Guid setup, SubmissionKind kind, string code = "code")
    {
        using var client = _factory.ClientFor(_sub);
        var response = await PostAsync(client, setup, kind, code);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var detail = (await response.Content.ReadFromJsonAsync<SubmissionDetail>(Token))!;
        Assert.Equal($"/api/v1/submissions/{detail.Id}", response.Headers.Location!.ToString());

        return detail;
    }

    private async Task<SubmissionDetail> RunToEndAsync(Guid setup, SubmissionKind kind, string code = "code")
    {
        SubmissionDetail queued = await CreateAsync(setup, kind, code);
        await ProcessAsync();

        return await ReadAsync(queued.Id);
    }

    private async Task<SubmissionDetail> ReadAsync(Guid id)
    {
        using var client = _factory.ClientFor(_sub);
        return (await client.GetFromJsonAsync<SubmissionDetail>($"/api/v1/submissions/{id}", Token))!;
    }

    private async Task ProcessAsync()
    {
        while (_factory.Bus.Pending.Count > 0)
        {
            await ExecuteAsync("update submission_jobs set available_at = now() where status = 'pending'");
            await _factory.Bus.DeliverNextAsync(_factory.Services, Token);
        }
    }

    private async Task<string[]> AttemptsAsync()
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);

        return
        [
            .. await connection.QueryAsync<string>(
                """
                select concat_ws(' ', step_type, attempt_number, status, checks)
                from submission_job_attempts
                order by started_at, step_position, attempt_number
                """
            ),
        ];
    }

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);

        return (await connection.ExecuteScalarAsync<T>(sql))!;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(sql);
    }
}
