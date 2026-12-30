using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackDuel.Server.Platform.Http;

namespace StackDuel.Server.Tests.Http;

public sealed class Auth0AuthenticationExtensionsTests
{
    [Fact]
    public void AddAuth0_ValidatesTokensAgainstTheConfiguredTenant()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(
            new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Auth0:Domain"] = "tenant.auth0.com",
                        ["Auth0:Audience"] = "https://api.test",
                    }
                )
                .Build()
        );

        services.AddAuth0();

        using var provider = services.BuildServiceProvider();
        var options = provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        Assert.Equal("https://tenant.auth0.com/", options.Authority);
        Assert.Equal("https://api.test", options.Audience);
        Assert.True(options.TokenValidationParameters.ValidateAudience);
        Assert.True(options.TokenValidationParameters.ValidateIssuerSigningKey);
        Assert.Equal("sub", options.TokenValidationParameters.NameClaimType);
        Assert.False(options.MapInboundClaims);
    }
}
