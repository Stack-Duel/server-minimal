using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Operations;

namespace StackDuel.Server.Tests.Features.Studio;

public sealed class StudioProblemMappingTests
{
    private static readonly SaveProblemRequest Valid = new("Two Sum", new string('q', 60), 300, ["arrays"]);

    [Fact]
    public void Read_ReturnsTheContentAndSlug()
    {
        var (content, slug, errors) = StudioProblemMapping.Read(
            Valid with
            {
                Tags = [" Arrays ", "arrays", "hash-map"],
            }
        );

        Assert.Empty(errors);
        Assert.Equal("two-sum", slug!.Value);
        Assert.Equal(["arrays", "hash-map"], content!.Tags.Select(tag => tag.Value));
    }

    [Fact]
    public void Read_ReportsEveryMissingField()
    {
        var (content, slug, errors) = StudioProblemMapping.Read(new SaveProblemRequest(null, null, null, null));

        Assert.Null(content);
        Assert.Null(slug);
        Assert.Equal(["Title", "Question", "Difficulty"], errors.Select(error => error.Identifier));
    }

    [Fact]
    public void Read_RefusesATitleWithNothingToBuildASlugFrom()
    {
        var (_, _, errors) = StudioProblemMapping.Read(Valid with { Title = "!!!" });

        Assert.Equal(["Title"], errors.Select(error => error.Identifier));
    }

    [Fact]
    public void Read_RefusesTooManyTags()
    {
        string[] tags = [.. Enumerable.Range(1, 11).Select(number => $"tag-{number}")];

        var (_, _, errors) = StudioProblemMapping.Read(Valid with { Tags = tags });

        Assert.Equal(["Tags"], errors.Select(error => error.Identifier));
    }
}
