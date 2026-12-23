using StackDuel.DbMigrator.Migrations;

namespace StackDuel.DbMigrator.Tests;

public class ScriptGroupTests
{
    [Fact]
    public void JournalTable_IsNamedAfterTheGroup()
    {
        Assert.Equal("dbup_schema_journal", ScriptGroups.Schema.JournalTable);
        Assert.Equal("dbup_reference_journal", ScriptGroups.Reference.JournalTable);
    }

    [Fact]
    public void EveryGroup_JournalsIntoItsOwnTable()
    {
        string[] tables = [.. SeedScriptGroups.Everything.Select(group => group.JournalTable)];

        Assert.Equal(tables.Length, tables.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void EveryGroup_HasAUniqueName()
    {
        string[] names = [.. SeedScriptGroups.Everything.Select(group => group.Name)];

        Assert.Equal(names.Length, names.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Everything_IsTheMigrateGroupsFollowedByTheSeedGroups()
    {
        Assert.Equal(["schema", "reference", "dev", "e2e"], SeedScriptGroups.Everything.Select(group => group.Name));
    }

    [Fact]
    public void Owns_MatchesOnlyItsOwnResourcePrefix()
    {
        Assert.True(ScriptGroups.Schema.Owns("StackDuel.DbMigrator.Scripts.Schema.202601010000_init.sql"));
        Assert.False(ScriptGroups.Schema.Owns("StackDuel.DbMigrator.Scripts.Reference.202601010000_init.sql"));
    }

    [Fact]
    public void ToScriptName_StripsTheResourcePrefix()
    {
        string scriptName = ScriptGroups.Schema.ToScriptName(
            "StackDuel.DbMigrator.Scripts.Schema.202601010000_init.sql"
        );

        Assert.Equal("202601010000_init.sql", scriptName);
    }

    [Theory]
    [InlineData("Repeatable.views.sql", true)]
    [InlineData("202601010000_init.sql", false)]
    [InlineData("repeatable.views.sql", false)]
    public void IsRepeatable_RecognisesTheRepeatableFolder(string scriptName, bool expected)
    {
        Assert.Equal(expected, ScriptGroup.IsRepeatable(scriptName));
    }

    [Fact]
    public void Load_ReadsTheEmbeddedSchemaScripts()
    {
        var scripts = EmbeddedScriptSource.Load(ScriptGroups.Schema);

        Assert.NotEmpty(scripts);
        Assert.All(scripts, script => Assert.False(string.IsNullOrWhiteSpace(script.Contents)));
    }

    [Fact]
    public void Load_OrdersScriptsByName()
    {
        string[] names = [.. EmbeddedScriptSource.Load(ScriptGroups.Schema).Select(script => script.Name)];

        Assert.Equal([.. names.OrderBy(name => name, StringComparer.Ordinal)], names);
    }
}
