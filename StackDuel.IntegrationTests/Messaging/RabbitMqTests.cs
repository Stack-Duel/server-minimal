using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using StackDuel.IntegrationTests.Problems;
using StackDuel.IntegrationTests.Submissions;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Domain.Enums;
using StackDuel.Server.Features.Submissions.Messages;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Platform.Messaging;
using Testcontainers.RabbitMq;

namespace StackDuel.IntegrationTests.Messaging;

public sealed class RabbitMqFixture : IAsyncLifetime
{
    private readonly RabbitMqContainer _container = new RabbitMqBuilder("rabbitmq:4.4-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .WithCleanUp(true)
        .Build();

    public Uri Address => new(_container.GetConnectionString());

    public Dictionary<string, string?> Settings =>
        new()
        {
            ["MessageBus:Transport"] = "RabbitMQ",
            ["MessageBus:RabbitMQ:Host"] = Address.Host,
            ["MessageBus:RabbitMQ:Port"] = Address.Port.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}

[Collection(IntegrationTestCollection.Name)]
public sealed class RabbitMqTests(PostgresFixture postgres, RabbitMqFixture rabbit) : IClassFixture<RabbitMqFixture>
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASubmission_RunsFromStartToFinish()
    {
        await using ApiFactory factory = new(postgres) { UsesRabbitMq = true };
        foreach (var (key, value) in rabbit.Settings)
            factory.Settings[key] = value;
        factory.Settings["Execution:RunWorker"] = "true";
        int checks = 0;
        factory.Judge0.Run = run => ++checks <= 2 ? new FakeResult(2) : new FakeResult(Stdout: $"\n{run.Marker}2\n");
        using var client = factory.ClientFor($"auth0|{Guid.NewGuid():N}");
        (
            await client.PutAsJsonAsync(
                "/api/v1/me",
                new UpsertMyProfileRequest($"p{Guid.NewGuid():N}"[..20], null, null),
                Token
            )
        ).EnsureSuccessStatusCode();
        Guid problem = await ProblemDatabase.InsertAsync(postgres, new SeedProblem("Rabbit Problem"), Token);
        Guid setup = await ProblemSetupDatabase.PublishAsync(
            postgres,
            problem,
            ProblemSetupDatabase.Python,
            "3.14",
            new SeedSetup
            {
                EntryPoint = "double",
                Signature = """{"parameters": [{"name": "value", "type": "integer"}], "returnType": "integer"}""",
                TestCases = [new("[1]", "2")],
            },
            Token
        );

        var response = await client.PostAsJsonAsync(
            $"/api/v1/problems/rabbit-problem/setups/{setup}/submissions",
            new CreateSubmissionRequest(SubmissionKind.Run, "code"),
            Token
        );
        var detail = (await response.Content.ReadFromJsonAsync<SubmissionDetail>(Token))!;

        for (int tries = 0; tries < 100 && detail.CompletedAt is null; tries++)
        {
            await Task.Delay(100, Token);
            detail = (await client.GetFromJsonAsync<SubmissionDetail>(response.Headers.Location, Token))!;
        }

        Assert.Equal(SubmissionStatus.Accepted, detail.Status);
    }

    [Fact]
    public async Task ADelayedMessage_ArrivesWhenItIsDue_WithoutHoldingUpOthers()
    {
        await using RabbitMqMessageBus bus = CreateBus();
        ConcurrentQueue<(Guid Id, TimeSpan At)> received = new();
        var clock = Stopwatch.StartNew();
        await using var subscription = await bus.SubscribeAsync<SubmissionCreatedMessage>(
            (message, _) =>
            {
                received.Enqueue((message.SubmissionId, clock.Elapsed));
                return Task.CompletedTask;
            },
            2,
            Token
        );
        Guid hour = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid now = Guid.NewGuid();

        TimeSpan sent = clock.Elapsed;
        await bus.PublishAsync(new SubmissionCreatedMessage(hour), TimeSpan.FromHours(1), Token);
        await bus.PublishAsync(new SubmissionCreatedMessage(second), TimeSpan.FromSeconds(1), Token);
        await bus.PublishAsync(new SubmissionCreatedMessage(now), TimeSpan.Zero, Token);
        await WaitForAsync(() => received.Count == 2);

        Assert.Equal([now, second], received.Select(each => each.Id));
        Assert.True(received.Last().At - sent >= TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task AMessageThatFailed_IsDeliveredAgain_ButAnUnreadableOneIsDropped()
    {
        await using RabbitMqMessageBus bus = CreateBus();
        ConcurrentQueue<Guid> received = new();
        await using var subscription = await bus.SubscribeAsync<SubmissionJobContinuationMessage>(
            (message, _) =>
            {
                received.Enqueue(message.SubmissionId);
                return received.Count == 1 ? throw new IOException("First try fails.") : Task.CompletedTask;
            },
            1,
            Token
        );
        await using IConnection connection = await new ConnectionFactory { Uri = rabbit.Address }.CreateConnectionAsync(
            Token
        );
        await using IChannel channel = await connection.CreateChannelAsync(cancellationToken: Token);
        await channel.BasicPublishAsync("", SubmissionJobContinuationMessage.QueueName, "not json"u8.ToArray(), Token);
        Guid id = Guid.NewGuid();

        await bus.PublishAsync(new SubmissionJobContinuationMessage(id), TimeSpan.Zero, Token);
        await WaitForAsync(() => received.Count == 2);

        Assert.Equal([id, id], received);
    }

    private RabbitMqMessageBus CreateBus() =>
        new(
            new ConfigurationBuilder().AddInMemoryCollection(rabbit.Settings).Build(),
            NullLogger<RabbitMqMessageBus>.Instance
        );

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        while (!condition())
            await Task.Delay(50, timeout.Token);
    }
}
