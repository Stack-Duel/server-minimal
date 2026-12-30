using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests.Commands;

[Collection(ConsoleTestCollection.Name)]
public sealed class NewScriptCommandRunTests : IDisposable
{
    private readonly ConsoleScope _console = new();
    private readonly TemporaryDirectory _directory = new();
    private readonly string _originalDirectory = Directory.GetCurrentDirectory();

    public NewScriptCommandRunTests() => Directory.SetCurrentDirectory(_directory.Path);

    [Theory]
    [InlineData("schema", "StackDuel.DbMigrator/Scripts/Schema")]
    [InlineData("reference", "Scripts/Reference")]
    [InlineData("DEV", "Scripts/Dev")]
    [InlineData("e2e", "Scripts/E2E")]
    public async Task NewScript_CreatesTheFileInTheGroupDirectory(string group, string folder)
    {
        string scripts = Directory.CreateDirectory(Path.Combine(_directory.Path, folder)).FullName;

        int exitCode = await RunAsync(group, "add-table");

        Assert.Equal(UpgradeRunner.Success, exitCode);
        Assert.EndsWith("_add-table.sql", Assert.Single(Directory.GetFiles(scripts)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nope", "add-table", "Unknown script group.")]
    [InlineData("dev", "add-table", "Could not find the script group directory.")]
    [InlineData("schema", "not valid", "Script name must start with")]
    public async Task NewScript_ExplainsWhyNothingWasCreated(string group, string name, string message)
    {
        string scripts = Directory.CreateDirectory(Path.Combine(_directory.Path, "Scripts", "Schema")).FullName;

        int exitCode = await RunAsync(group, name);

        Assert.Equal(UpgradeRunner.Failure, exitCode);
        Assert.Contains(message, _console.Output, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(scripts));
    }

    public void Dispose()
    {
        Directory.SetCurrentDirectory(_originalDirectory);
        _directory.Dispose();
        _console.Dispose();
    }

    private static Task<int> RunAsync(string group, string name) =>
        ConsoleScope.RunAsync(NewScriptCommand.Create(), group, name);
}
