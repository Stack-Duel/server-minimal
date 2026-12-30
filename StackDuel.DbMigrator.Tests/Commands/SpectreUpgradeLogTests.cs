using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class SpectreUpgradeLogTests : IDisposable
{
    private readonly ConsoleScope _console = new();

    [Theory]
    [InlineData(true, "trace 1\ndebug 2\ninfo 3\nwarning 4\nerror 5\n")]
    [InlineData(false, "warning 4\nerror 5\n")]
    public void Log_WritesDetailsOnlyWhenVerbose(bool verbose, string expected)
    {
        SpectreUpgradeLog log = new(verbose);

        log.LogTrace("trace {0}", 1);
        log.LogDebug("debug {0}", 2);
        log.LogInformation("info {0}", 3);
        log.LogWarning("warning {0}", 4);
        log.LogError("error {0}", 5);

        Assert.Equal(expected, _console.Output);
    }

    [Fact]
    public void LogError_ShowsTheWholeCauseOfAnException()
    {
        InvalidOperationException exception = new("outer [detail]", new ArgumentException("inner"));

        new SpectreUpgradeLog(verbose: false).LogError(exception, "Script {0} failed", "users.sql");

        Assert.Contains("Script users.sql failed", _console.Output, StringComparison.Ordinal);
        Assert.Contains("InvalidOperationException outer [detail]", _console.Output, StringComparison.Ordinal);
        Assert.Contains("caused by ArgumentException inner", _console.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void LogError_ShortensALongStackTrace()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ThrowAtDepth(20));

        new SpectreUpgradeLog(verbose: false).LogError(exception, "Script failed");

        Assert.Contains("more frame(s)", _console.Output, StringComparison.Ordinal);
    }

    public void Dispose() => _console.Dispose();

    private static int ThrowAtDepth(int depth) =>
        depth == 0 ? throw new InvalidOperationException("deep") : ThrowAtDepth(depth - 1) + 1;
}
