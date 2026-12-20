using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Tests;

public class LogTemplateTests
{
    [Fact]
    public void Render_ReturnsTheTemplateWhenThereAreNoArguments()
    {
        Assert.Equal("Nothing to apply", LogTemplate.Render("Nothing to apply", []));
    }

    [Fact]
    public void Render_ReturnsTheTemplateWhenItHasNoPlaceholders()
    {
        Assert.Equal("Nothing to apply", LogTemplate.Render("Nothing to apply", ["unused"]));
    }

    [Fact]
    public void Render_SubstitutesArgumentsInOrder()
    {
        Assert.Equal(
            "Applied init.sql to stackduel",
            LogTemplate.Render("Applied {Script} to {Database}", ["init.sql", "stackduel"])
        );
    }

    [Fact]
    public void Render_IgnoresPlaceholderNames()
    {
        Assert.Equal("a then b", LogTemplate.Render("{First} then {Second}", ["a", "b"]));
    }

    [Fact]
    public void Render_LeavesTrailingPlaceholdersWhenArgumentsRunOut()
    {
        Assert.Equal("a and {Second}", LogTemplate.Render("{First} and {Second}", ["a"]));
    }

    [Fact]
    public void Render_RendersANullArgumentAsEmpty()
    {
        Assert.Equal("value: ", LogTemplate.Render("value: {Value}", [null!]));
    }

    [Fact]
    public void Render_KeepsTextAfterTheLastPlaceholder()
    {
        Assert.Equal("ran init.sql ok", LogTemplate.Render("ran {Script} ok", ["init.sql"]));
    }

    [Fact]
    public void Render_StopsAtAnUnclosedPlaceholder()
    {
        Assert.Equal("broken {Script", LogTemplate.Render("broken {Script", ["init.sql"]));
    }
}
