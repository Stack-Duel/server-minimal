using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StackDuel.Jobs.Jobs;

namespace StackDuel.Jobs.Tests;

public class DatabaseCheckJobTests
{
    [Fact]
    public async Task Run_FailsWhenNoConnectionStringIsConfigured()
    {
        DatabaseCheckJob job = new(new ConfigurationBuilder().Build(), NullLogger<DatabaseCheckJob>.Instance);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            job.RunAsync(TestContext.Current.CancellationToken)
        );

        Assert.Contains("DefaultConnection", exception.Message, StringComparison.Ordinal);
    }
}
