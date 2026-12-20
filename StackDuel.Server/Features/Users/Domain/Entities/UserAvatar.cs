using StackDuel.Server.Features.Users.Domain.ValueObjects;

namespace StackDuel.Server.Features.Users.Domain.Entities;

public sealed class UserAvatar
{
    public UserAvatar(Guid userId, ImageUrl imageUrl)
    {
        UserId = userId;
        ImageUrl = imageUrl ?? throw new ArgumentNullException(nameof(imageUrl));
        CreatedAt = DateTime.UtcNow;
    }

    private UserAvatar() { }

    public Guid UserId { get; private set; }

    public ImageUrl ImageUrl { get; private set; } = null!;

    public DateTime CreatedAt { get; private set; }
}
