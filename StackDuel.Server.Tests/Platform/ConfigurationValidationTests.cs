using Microsoft.Extensions.Configuration;
using StackDuel.Server.Platform.Persistence;
using StackDuel.Server.Settings;

namespace StackDuel.Server.Tests.Platform;

public sealed class ConfigurationValidationTests
{
    [Fact]
    public void RequireConnectionString_ReturnsTheConfiguredValue()
    {
        var configuration = Build(("ConnectionStrings:DefaultConnection", "  Host=localhost  "));

        Assert.Equal("Host=localhost", PersistenceExtensions.RequireConnectionString(configuration));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RequireConnectionString_RejectsAMissingValue(string? value)
    {
        var configuration = Build(("ConnectionStrings:DefaultConnection", value));

        var exception = Assert.Throws<InvalidOperationException>(() =>
            PersistenceExtensions.RequireConnectionString(configuration)
        );

        Assert.Contains("DefaultConnection", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Auth0Options_BuildsTheAuthorityFromTheDomain()
    {
        var options = Auth0Options.FromConfiguration(
            Build(("Auth0:Domain", " tenant.auth0.com/ "), ("Auth0:Audience", " https://api.test "))
        );

        Assert.Equal("https://tenant.auth0.com/", options.Authority);
        Assert.Equal("https://api.test", options.Audience);
    }

    [Theory]
    [InlineData(null, "https://api.test")]
    [InlineData("tenant.auth0.com", null)]
    [InlineData("", "")]
    public void Auth0Options_RejectsIncompleteConfiguration(string? domain, string? audience)
    {
        var configuration = Build(("Auth0:Domain", domain), ("Auth0:Audience", audience));

        Assert.Throws<InvalidOperationException>(() => Auth0Options.FromConfiguration(configuration));
    }

    private static IConfiguration Build(params (string Key, string? Value)[] entries) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(entries.ToDictionary(entry => entry.Key, entry => entry.Value))
            .Build();
}
