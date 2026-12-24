using Ardalis.Result;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Operations;
using StackDuel.Server.Features.Users.Operations.UpdateMyVisibility;

namespace StackDuel.Server.Tests.Features.Users.Operations;

public sealed class UpdateMyVisibilityTests
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Validator_AcceptsAnExplicitValue(bool isPrivate)
    {
        UpdateMyVisibilityValidator validator = new();

        var result = await validator.ValidateAsync(
            new UpdateMyVisibilityCommand("auth0|user-1", new UpdateMyVisibilityRequest(isPrivate)),
            Token
        );

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Validator_RejectsAMissingValue_AndNamesTheField()
    {
        UpdateMyVisibilityValidator validator = new();

        var result = await validator.ValidateAsync(
            new UpdateMyVisibilityCommand("auth0|user-1", new UpdateMyVisibilityRequest(null)),
            Token
        );

        var error = Assert.Single(result.Errors);
        Assert.Equal("IsPrivate", error.PropertyName);
        Assert.Equal("IsPrivate is required.", error.ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handler_ReturnsUnauthorized_WithoutASubject_BeforeTouchingTheDatabase(string? sub)
    {
        // Dependencies are null on purpose: the handler must reject the request before using any of them.
        UpdateMyVisibilityHandler handler = new(null!, null!, null!);

        var result = await handler.Handle(
            new UpdateMyVisibilityCommand(sub, new UpdateMyVisibilityRequest(true)),
            Token
        );

        Assert.Equal(ResultStatus.Unauthorized, result.Status);
    }
}

public sealed class ProfileWriteLockTests
{
    [Fact]
    public void KeyFor_IsStableForTheSameSubject()
    {
        Assert.Equal(ProfileWriteLock.KeyFor("auth0|user-1"), ProfileWriteLock.KeyFor("auth0|user-1"));
    }

    [Fact]
    public void KeyFor_DiffersBetweenSubjects()
    {
        Assert.NotEqual(ProfileWriteLock.KeyFor("auth0|user-1"), ProfileWriteLock.KeyFor("auth0|user-2"));
    }

    [Fact]
    public void Namespace_IsUnchanged_SoProfileWritesKeepSharingOneLock()
    {
        // Changing this would stop the profile upsert and the visibility update from serializing against
        // writers still running the old build during a rolling deploy.
        Assert.Equal("user-profile-upsert", ProfileWriteLock.Namespace);
    }
}
