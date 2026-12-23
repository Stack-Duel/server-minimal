using StackDuel.Server.Features.Users.Domain.Entities;
using StackDuel.Server.Features.Users.Domain.Events;
using StackDuel.Server.Features.Users.Domain.Exceptions;
using StackDuel.Server.Features.Users.Domain.Factories;
using StackDuel.Server.Features.Users.Domain.ValueObjects;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests.Features.Users.Domain;

public sealed class UserDomainTests
{
    [Fact]
    public void User_InitializesIdentityAndDefaultProfileState()
    {
        var user = UserSut().Sut;

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("player_one", user.Username.Value);
        Assert.Equal("auth0|user-1", user.Sub);
        Assert.Equal("tenant-1", user.Tenant);
        Assert.Null(user.Bio);
        Assert.Null(user.ImageUrl);
        Assert.Null(user.SetupCompletedAt);
        Assert.Null(user.UsernameLastChangedAt);
        Assert.False(user.IsPrivate);
        Assert.Empty(user.DomainEvents);
    }

    [Fact]
    public void User_RejectsMissingSubject()
    {
        Assert.Throws<InvalidUserSubException>(static () => new User(new Username("player"), " "));
    }

    [Fact]
    public void User_RejectsMissingUsername()
    {
        Assert.Throws<InvalidUsernameException>(static () => new User(null!, "auth0|user-1"));
    }

    [Fact]
    public void ChangeUsername_UpdatesUsernameAndLastChangedTime()
    {
        var user = UserSut().Sut;

        user.ChangeUsername(new Username("player_two"));

        Assert.Equal("player_two", user.Username.Value);
        Assert.NotNull(user.UsernameLastChangedAt);
    }

    [Fact]
    public void ChangeUsername_EnforcesCooldownAfterFirstChange()
    {
        var user = UserSut().Sut;
        user.ChangeUsername(new Username("player_two"));

        Assert.Throws<UsernameCooldownException>(() => user.ChangeUsername(new Username("player_three")));
        Assert.Equal("player_two", user.Username.Value);
    }

    [Fact]
    public void UpdateBioAndImageUrl_AcceptsAndClearsValues()
    {
        var user = UserSut().Sut;
        Bio bio = new("A profile bio");
        ImageUrl imageUrl = new("https://example.com/avatar.png");

        user.UpdateBio(bio);
        user.UpdateImageUrl(imageUrl);

        Assert.Equal(bio, user.Bio);
        Assert.Equal(imageUrl, user.ImageUrl);

        user.UpdateBio(null);
        user.UpdateImageUrl(null);

        Assert.Null(user.Bio);
        Assert.Null(user.ImageUrl);
    }

    [Fact]
    public void CompleteSetup_IsIdempotent()
    {
        var user = UserSut().Sut;

        user.CompleteSetup();
        var firstCompletion = user.SetupCompletedAt;
        user.CompleteSetup();

        Assert.NotNull(firstCompletion);
        Assert.Equal(firstCompletion, user.SetupCompletedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetPrivate_ChangesPrivacy(bool isPrivate)
    {
        var user = UserSut().Sut;

        user.SetPrivate(isPrivate);

        Assert.Equal(isPrivate, user.IsPrivate);
    }

    [Fact]
    public void MarkCreated_AddsCreatedEventWithAggregateId()
    {
        var user = UserSut().Sut;

        user.MarkCreated();

        var createdEvent = Assert.IsType<UserCreatedDomainEvent>(Assert.Single(user.DomainEvents));
        Assert.Equal(user.Id, createdEvent.UserId);
    }

    [Fact]
    public void UserFactory_CreatesUserAndMarksItCreated()
    {
        var factory = new SutProvider<UserFactory>().Create().Sut;

        var user = factory.Create(
            new CreateUserParams("player_one", "auth0|user-1", "https://example.com/avatar.png", "tenant-1")
        );

        Assert.Equal("player_one", user.Username.Value);
        Assert.Equal("auth0|user-1", user.Sub);
        Assert.Equal("tenant-1", user.Tenant);
        Assert.Equal("https://example.com/avatar.png", user.ImageUrl?.Value);
        Assert.IsType<UserCreatedDomainEvent>(Assert.Single(user.DomainEvents));
    }

    [Fact]
    public void UserFactory_AllowsMissingImageUrl()
    {
        var factory = new SutProvider<UserFactory>().Create().Sut;

        var user = factory.Create(new CreateUserParams("player_one", "auth0|user-1", null));

        Assert.Null(user.ImageUrl);
    }

    private static SutProvider<User> UserSut()
    {
        return new SutProvider<User>()
            .SetDependency(new Username("player_one"), "username")
            .SetDependency("auth0|user-1", "sub")
            .SetDependency<string?>("tenant-1", "tenant")
            .Create();
    }
}
