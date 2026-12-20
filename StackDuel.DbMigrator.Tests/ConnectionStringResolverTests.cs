using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests;

public class ConnectionStringResolverTests
{
    private const string EnvironmentVariable = "ConnectionStrings__DefaultConnection";

    [Fact]
    public void Resolve_ReturnsACommandLineConnectionThatAlreadyHasAPassword()
    {
        const string connectionString = "Host=localhost;Database=stackduel;Username=postgres;Password=secret";

        Assert.Equal(connectionString, ConnectionStringResolver.Resolve(connectionString));
    }

    [Fact]
    public void Resolve_PrefersTheCommandLineOverTheEnvironment()
    {
        const string fromCommandLine = "Host=explicit;Database=stackduel;Username=postgres;Password=secret";
        string? original = Environment.GetEnvironmentVariable(EnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(
                EnvironmentVariable,
                "Host=from-environment;Database=other;Username=postgres;Password=secret"
            );

            Assert.Equal(fromCommandLine, ConnectionStringResolver.Resolve(fromCommandLine));
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, original);
        }
    }

    [Fact]
    public void Resolve_FallsBackToTheEnvironmentWhenNoConnectionIsPassed()
    {
        const string fromEnvironment = "Host=from-environment;Database=stackduel;Username=postgres;Password=secret";
        string? original = Environment.GetEnvironmentVariable(EnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, fromEnvironment);

            Assert.Equal(fromEnvironment, ConnectionStringResolver.Resolve(null));
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, original);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_TreatsABlankCommandLineValueAsAbsent(string fromCommandLine)
    {
        const string fromEnvironment = "Host=from-environment;Database=stackduel;Username=postgres;Password=secret";
        string? original = Environment.GetEnvironmentVariable(EnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, fromEnvironment);

            Assert.Equal(fromEnvironment, ConnectionStringResolver.Resolve(fromCommandLine));
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, original);
        }
    }
}
