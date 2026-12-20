using StackDuel.DbMigrator.Commands;

namespace StackDuel.DbMigrator.Tests;

public class NewScriptCommandTests
{
    private static readonly DateOnly March = new(2026, 3, 14);

    [Fact]
    public void CreateScript_UsesTheDateAndFirstSequenceInAnEmptyDirectory()
    {
        using TemporaryDirectory directory = new();

        string created = NewScriptCommand.CreateScript(directory.Path, "add-match-table", March);

        Assert.Equal("202603140000_add-match-table.sql", Path.GetFileName(created));
    }

    [Fact]
    public void CreateScript_CreatesAnEmptyFileOnDisk()
    {
        using TemporaryDirectory directory = new();

        string created = NewScriptCommand.CreateScript(directory.Path, "seed", March);

        Assert.True(File.Exists(created));
        Assert.Empty(File.ReadAllText(created));
    }

    [Fact]
    public void CreateScript_TakesTheNextSequenceForTheSameDay()
    {
        using TemporaryDirectory directory = new();
        directory.Touch("202603140000_first.sql");
        directory.Touch("202603140001_second.sql");

        string created = NewScriptCommand.CreateScript(directory.Path, "third", March);

        Assert.Equal("202603140002_third.sql", Path.GetFileName(created));
    }

    [Fact]
    public void CreateScript_IgnoresScriptsFromOtherDays()
    {
        using TemporaryDirectory directory = new();
        directory.Touch("202601010007_older.sql");

        string created = NewScriptCommand.CreateScript(directory.Path, "today", March);

        Assert.Equal("202603140000_today.sql", Path.GetFileName(created));
    }

    [Fact]
    public void CreateScript_ContinuesPastGapsInTheSequence()
    {
        using TemporaryDirectory directory = new();
        directory.Touch("202603140005_fifth.sql");

        string created = NewScriptCommand.CreateScript(directory.Path, "next", March);

        Assert.Equal("202603140006_next.sql", Path.GetFileName(created));
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("-leading-hyphen")]
    [InlineData("dots.not.allowed")]
    [InlineData("")]
    public void CreateScript_RejectsNamesOutsideTheAllowedPattern(string scriptName)
    {
        using TemporaryDirectory directory = new();

        Assert.Throws<ArgumentException>(() => NewScriptCommand.CreateScript(directory.Path, scriptName, March));
    }

    [Theory]
    [InlineData("add_underscores")]
    [InlineData("add-hyphens")]
    [InlineData("0starts-with-digit")]
    public void CreateScript_AcceptsNamesInsideTheAllowedPattern(string scriptName)
    {
        using TemporaryDirectory directory = new();

        string created = NewScriptCommand.CreateScript(directory.Path, scriptName, March);

        Assert.EndsWith($"_{scriptName}.sql", created, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateScript_ThrowsWhenTheGroupDirectoryIsMissing()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"stackduel-missing-{Guid.NewGuid():N}");

        Assert.Throws<DirectoryNotFoundException>(() => NewScriptCommand.CreateScript(missing, "anything", March));
    }
}
