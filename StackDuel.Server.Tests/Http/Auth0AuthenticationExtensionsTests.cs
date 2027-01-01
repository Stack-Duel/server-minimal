using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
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
        JwtBearerOptions options = ConfiguredOptions();

        Assert.Equal("https://tenant.auth0.com/", options.Authority);
        Assert.Equal("https://api.test", options.Audience);
        Assert.True(options.TokenValidationParameters.ValidateAudience);
        Assert.True(options.TokenValidationParameters.ValidateIssuerSigningKey);
        Assert.Equal("sub", options.TokenValidationParameters.NameClaimType);
        Assert.False(options.MapInboundClaims);
    }

    [Theory]
    [InlineData("/hubs/submissions", "token")]
    [InlineData("/api/v1/me", null)]
    public async Task AddAuth0_ReadsTokensFromTheAddress_OnlyForHubs(string path, string? expected)
    {
        JwtBearerOptions options = ConfiguredOptions();
        DefaultHttpContext http = new();
        http.Request.Path = path;
        http.Request.QueryString = new QueryString("?access_token=token");
        AuthenticationScheme scheme = new(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
        MessageReceivedContext context = new(http, scheme, options);

        await options.Events.MessageReceived(context);

        Assert.Equal(expected, context.Token);
    }

    private static JwtBearerOptions ConfiguredOptions()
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

        return provider
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
    }
}
