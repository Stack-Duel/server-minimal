using StackDuel.DbMigrator.Commands;
using StackDuel.DbMigrator.Migrations;

namespace StackDuel.DbMigrator.Tests;

public class GroupSelectionTests
{
    [Fact]
    public void TryResolve_WithNoNamesSelectsEveryAllowedGroup()
    {
        bool resolved = GroupSelection.TryResolve([], ScriptGroups.All, out IReadOnlyList<ScriptGroup> selected);

        Assert.True(resolved);
        Assert.Equal(ScriptGroups.All, selected);
    }

    [Fact]
    public void TryResolve_MatchesNamesCaseInsensitively()
    {
        bool resolved = GroupSelection.TryResolve(
            ["SCHEMA"],
            ScriptGroups.All,
            out IReadOnlyList<ScriptGroup> selected
        );

        Assert.True(resolved);
        Assert.Equal([ScriptGroups.Schema], selected);
    }

    [Fact]
    public void TryResolve_KeepsTheAllowedOrderRatherThanTheRequestedOrder()
    {
        bool resolved = GroupSelection.TryResolve(
            ["reference", "schema"],
            ScriptGroups.All,
            out IReadOnlyList<ScriptGroup> selected
        );

        Assert.True(resolved);
        Assert.Equal(["schema", "reference"], selected.Select(group => group.Name));
    }

    [Fact]
    public void TryResolve_FailsOnAnUnknownName()
    {
        bool resolved = GroupSelection.TryResolve(
            ["nonsense"],
            ScriptGroups.All,
            out IReadOnlyList<ScriptGroup> selected
        );

        Assert.False(resolved);
        Assert.Empty(selected);
    }

    [Fact]
    public void TryResolve_FailsWhenTheGroupIsRealButNotAllowedHere()
    {
        bool resolved = GroupSelection.TryResolve(["dev"], ScriptGroups.All, out IReadOnlyList<ScriptGroup> selected);

        Assert.False(resolved);
        Assert.Empty(selected);
    }

    [Fact]
    public void TryResolve_DeduplicatesARepeatedName()
    {
        bool resolved = GroupSelection.TryResolve(
            ["schema", "schema"],
            ScriptGroups.All,
            out IReadOnlyList<ScriptGroup> selected
        );

        Assert.True(resolved);
        Assert.Equal([ScriptGroups.Schema], selected);
    }
}
