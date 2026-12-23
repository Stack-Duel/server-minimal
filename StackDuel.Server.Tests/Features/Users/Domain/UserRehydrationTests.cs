using StackDuel.Server.Features.Users.Domain.Entities;
using StackDuel.Server.Features.Users.Domain.Exceptions;
using StackDuel.Server.Features.Users.Domain.Factories;
using StackDuel.Server.Features.Users.Domain.ValueObjects;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests.Features.Users.Domain;

public sealed class UserRehydrationTests
{
    private static readonly Guid StoredId = Guid.CreateVersion7();
    private static readonly DateTime CreatedAt = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    private static readonly DateTime ChangedAt = new(2026, 6, 7, 8, 9, 10, DateTimeKind.Utc);
    private static readonly DateTime CompletedAt = new(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);

    [Fact]
    public void Rehydrate_RestoresEveryStoredField()
    {
        var user = Factory().Rehydrate(Stored());

        Assert.Equal(StoredId, user.Id);
        Assert.Equal("stored_name", user.Username.Value);
        Assert.Equal("auth0|stored", user.Sub);
        Assert.Equal("stored bio", user.Bio?.Value);
        Assert.Equal("https://example.com/stored.png", user.ImageUrl?.Value);
        Assert.Equal("tenant-9", user.Tenant);
        Assert.Equal(ChangedAt, user.UsernameLastChangedAt);
        Assert.Equal(CreatedAt, user.CreatedAt);
        Assert.Equal(CompletedAt, user.SetupCompletedAt);
        Assert.True(user.IsPrivate);
    }

    [Fact]
    public void Rehydrate_RaisesNoDomainEvents()
    {
        var user = Factory().Rehydrate(Stored());

        Assert.Empty(user.DomainEvents);
    }

    [Fact]
    public void Rehydrate_LeavesOptionalValueObjectsNull()
    {
        var user = Factory().Rehydrate(Stored() with { Bio = null, ImageUrl = null, SetupCompletedAt = null });

        Assert.Null(user.Bio);
        Assert.Null(user.ImageUrl);
        Assert.Null(user.SetupCompletedAt);
    }

    [Fact]
    public void Rehydrate_RevalidatesStoredValueObjects()
    {
        Assert.Throws<InvalidUsernameException>(() => Factory().Rehydrate(Stored() with { Username = "bad name" }));
    }

    [Fact]
    public void Rehydrate_PreservesIdentityAcrossARoundTrip()
    {
        var created = Factory().Create(new CreateUserParams("round_trip", "auth0|round", null));

        var restored = Factory()
            .Rehydrate(
                new RehydrateUserParams(
                    created.Id,
                    created.Username.Value,
                    created.Sub,
                    null,
                    null,
                    null,
                    null,
                    created.CreatedAt,
                    null,
                    false
                )
            );

        Assert.Equal(created.Id, restored.Id);
        Assert.Equal(created.CreatedAt, restored.CreatedAt);
    }

    [Fact]
    public void RehydratedUser_StillEnforcesTheUsernameCooldown()
    {
        var user = Factory().Rehydrate(Stored() with { UsernameLastChangedAt = DateTime.UtcNow.AddDays(-1) });

        var exception = Assert.Throws<UsernameCooldownException>(() => user.ChangeUsername(new Username("new_name")));

        Assert.Equal(exception.LastChangedAt.AddDays(User.MaxDaysUntilUsernameChange), exception.AvailableAt);
    }

    [Fact]
    public void RehydratedUser_AllowsAUsernameChangeOnceTheCooldownHasPassed()
    {
        var user = Factory()
            .Rehydrate(
                Stored() with
                {
                    UsernameLastChangedAt = DateTime.UtcNow.AddDays(-(User.MaxDaysUntilUsernameChange + 1)),
                }
            );

        user.ChangeUsername(new Username("new_name"));

        Assert.Equal("new_name", user.Username.Value);
    }

    private static UserFactory Factory() => new SutProvider<UserFactory>().Create().Sut;

    private static RehydrateUserParams Stored() =>
        new(
            StoredId,
            "stored_name",
            "auth0|stored",
            "stored bio",
            "https://example.com/stored.png",
            "tenant-9",
            ChangedAt,
            CreatedAt,
            CompletedAt,
            IsPrivate: true
        );
}
