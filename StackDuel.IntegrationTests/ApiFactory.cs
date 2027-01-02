using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;
using StackDuel.IntegrationTests.Submissions;
using StackDuel.Server.Features.Execution.Engines.Judge0;
using StackDuel.Server.Platform.Messaging;

namespace StackDuel.IntegrationTests;

public sealed class ApiFactory(PostgresFixture postgres) : WebApplicationFactory<Program>
{
    public FakeJudge0 Judge0 { get; } = new();

    internal FakeMessageBus Bus { get; } = new();

    public bool UsesRabbitMq { get; init; }

    public string ConnectionString { get; init; } = postgres.ConnectionString;

    public Dictionary<string, string?> Settings { get; } =
        new() { ["Execution:RunWorker"] = "false", ["Execution:Judge0:BaseUrl"] = "https://judge0.test/api" };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(configuration =>
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>(Settings)
                {
                    ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                    ["Auth0:Domain"] = "stackduel-test.auth0.com",
                    ["Auth0:Audience"] = "https://api.stackduel.test",
                }
            )
        );
        builder.ConfigureTestServices(services =>
            services.AddHttpClient(Judge0Engine.EngineName).ConfigurePrimaryHttpMessageHandler(() => Judge0)
        );
        if (!UsesRabbitMq)
            builder.ConfigureTestServices(services => services.AddSingleton<IMessageBus>(Bus));

        builder.ConfigureTestServices(static services =>
            services
                .AddAuthentication(static options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationHandler.SchemeName,
                    static _ => { }
                )
        );
    }

    public HttpClient AnonymousClient() => CreateClient();

    public HttpClient ClientFor(string subject)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            TestAuthenticationHandler.SchemeName,
            subject
        );
        return client;
    }

    public HttpClient ClientWithoutSubject() => ClientFor(TestAuthenticationHandler.NoSubjectToken);
}

public sealed class TestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string NoSubjectToken = "no-sub";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string authorization = Request.Headers.Authorization.ToString();
        string prefix = $"{SchemeName} ";

        if (!authorization.StartsWith(prefix, StringComparison.Ordinal))
            return Task.FromResult(AuthenticateResult.NoResult());

        string subject = authorization[prefix.Length..];
        List<Claim> claims = subject == NoSubjectToken ? [] : [new Claim("sub", subject)];

        ClaimsIdentity identity = new(claims, SchemeName);
        AuthenticationTicket ticket = new(new ClaimsPrincipal(identity), SchemeName);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
