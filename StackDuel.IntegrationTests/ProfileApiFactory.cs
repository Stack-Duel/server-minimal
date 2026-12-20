using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace StackDuel.IntegrationTests;

public sealed class ProfileApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(static configuration =>
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Auth0:Domain"] = "stackduel-test.auth0.com",
                    ["Auth0:Audience"] = "https://api.stackduel.test",
                }
            )
        );
        builder.ConfigureTestServices(static services =>
            services
                .AddAuthentication(static options =>
                {
                    options.DefaultAuthenticateScheme = ProfileTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = ProfileTestAuthenticationHandler.SchemeName;
                    options.DefaultScheme = ProfileTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, ProfileTestAuthenticationHandler>(
                    ProfileTestAuthenticationHandler.SchemeName,
                    static _ => { }
                )
        );
    }
}

public sealed class ProfileTestAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ProfileIntegrationTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string authorization = Request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Test ", StringComparison.Ordinal))
            return Task.FromResult(AuthenticateResult.NoResult());

        string token = authorization["Test ".Length..];
        List<Claim> claims = [];
        if (token != "no-sub")
            claims.Add(new Claim("sub", "auth0|integration-user"));

        ClaimsIdentity identity = new(claims, SchemeName);
        ClaimsPrincipal principal = new(identity);
        AuthenticationTicket ticket = new(principal, SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
