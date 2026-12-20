using Microsoft.Extensions.DependencyInjection;
using StackDuel.Jobs;

namespace StackDuel.Jobs.Tests;

public class JobCatalogTests
{
    [Fact]
    public void Register_ResolvesAtLeastOneJob()
    {
        Assert.NotEmpty(RegisteredJobs());
    }

    [Fact]
    public void Register_GivesEveryJobAUniqueName()
    {
        string[] names = [.. RegisteredJobs().Select(job => job.Name)];

        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Register_GivesEveryJobANonEmptyName()
    {
        Assert.All(RegisteredJobs(), job => Assert.False(string.IsNullOrWhiteSpace(job.Name)));
    }

    [Fact]
    public void Register_IncludesTheDatabaseCheckJob()
    {
        Assert.Contains(RegisteredJobs(), job => job.Name == "database-check");
    }

    private static IReadOnlyList<IJob> RegisteredJobs()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build()
        );

        JobCatalog.Register(services);

        using ServiceProvider provider = services.BuildServiceProvider();

        return [.. provider.GetServices<IJob>()];
    }
}
