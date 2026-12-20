using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests;

public class ConnectionStringResolverTests
{
    private const string EnvironmentVariable = "ConnectionStrings__DefaultConnection";
    private const string FromEnvironment = "Host=from-environment;Database=stackduel;Username=postgres;Password=secret";
    private const string FromCommandLine = "Host=explicit;Database=stackduel;Username=postgres;Password=secret";

    [Fact]
    public void Resolve_ReturnsACommandLineConnectionThatAlreadyHasAPassword()
    {
        Assert.Equal(FromCommandLine, ConnectionStringResolver.Resolve(FromCommandLine));
    }

    [Fact]
    public void Resolve_PrefersTheCommandLineOverTheEnvironment()
    {
        using EnvironmentVariableScope environment = new(EnvironmentVariable, FromEnvironment);

        Assert.Equal(FromCommandLine, ConnectionStringResolver.Resolve(FromCommandLine));
    }

    [Fact]
    public void Resolve_FallsBackToTheEnvironmentWhenNoConnectionIsPassed()
    {
        using EnvironmentVariableScope environment = new(EnvironmentVariable, FromEnvironment);

        Assert.Equal(FromEnvironment, ConnectionStringResolver.Resolve(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_TreatsABlankCommandLineValueAsAbsent(string fromCommandLine)
    {
        using EnvironmentVariableScope environment = new(EnvironmentVariable, FromEnvironment);

        Assert.Equal(FromEnvironment, ConnectionStringResolver.Resolve(fromCommandLine));
    }
}
