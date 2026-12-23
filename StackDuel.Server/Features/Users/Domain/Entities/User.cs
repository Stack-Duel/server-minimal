using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Users.Domain.Events;
using StackDuel.Server.Features.Users.Domain.Exceptions;
using StackDuel.Server.Features.Users.Domain.ValueObjects;

namespace StackDuel.Server.Features.Users.Domain.Entities;

public sealed record RehydrateUserParams(
    Guid Id,
    string Username,
    string Sub,
    string? Bio,
    string? ImageUrl,
    string? Tenant,
    DateTime? UsernameLastChangedAt,
    DateTime CreatedAt,
    DateTime? SetupCompletedAt,
    bool IsPrivate
);

public sealed class User(Username username, string sub, string? tenant = null) : AggregateRoot
{
    internal static User Rehydrate(RehydrateUserParams parameters) =>
        new(new Username(parameters.Username), parameters.Sub, parameters.Tenant)
        {
            Id = parameters.Id,
            Bio = parameters.Bio is null ? null : new Bio(parameters.Bio),
            ImageUrl = parameters.ImageUrl is null ? null : new ImageUrl(parameters.ImageUrl),
            UsernameLastChangedAt = parameters.UsernameLastChangedAt,
            CreatedAt = parameters.CreatedAt,
            SetupCompletedAt = parameters.SetupCompletedAt,
            IsPrivate = parameters.IsPrivate,
        };

    public void ChangeUsername(Username username)
    {
        if (
            UsernameLastChangedAt.HasValue
            && DateTime.UtcNow - UsernameLastChangedAt.Value < TimeSpan.FromDays(MaxDaysUntilUsernameChange)
        )
            throw new UsernameCooldownException(
                UsernameLastChangedAt.Value,
                UsernameLastChangedAt.Value.AddDays(MaxDaysUntilUsernameChange)
            );

        Username = username;
        UsernameLastChangedAt = DateTime.UtcNow;
    }

    public void UpdateBio(Bio? bio)
    {
        Bio = bio;
    }

    public void UpdateImageUrl(ImageUrl? imageUrl)
    {
        ImageUrl = imageUrl;
    }

    public void CompleteSetup() => SetupCompletedAt ??= DateTime.UtcNow;

    public void SetPrivate(bool isPrivate) => IsPrivate = isPrivate;

    public void MarkCreated() => AddDomainEvent(new UserCreatedDomainEvent(Id));

    public string? Tenant { get; private set; } = tenant;

    public Bio? Bio { get; private set; }

    public ImageUrl? ImageUrl { get; private set; }

    public string Sub { get; private set; } =
        string.IsNullOrWhiteSpace(sub) ? throw new InvalidUserSubException() : sub;

    public Username Username { get; private set; } =
        username ?? throw new InvalidUsernameException("Username is required.");

    public DateTime? UsernameLastChangedAt { get; private set; }

    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    public DateTime? SetupCompletedAt { get; private set; }

    public bool IsPrivate { get; private set; }

    public static readonly int MaxDaysUntilUsernameChange = 30;
}
