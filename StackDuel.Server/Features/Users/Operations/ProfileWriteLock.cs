using System.Security.Cryptography;
using System.Text;

namespace StackDuel.Server.Features.Users.Operations;

/// <summary>
/// Per-user advisory lock shared by every operation that rewrites a user's profile row,
/// so concurrent writes for the same subject cannot overwrite each other's changes.
/// </summary>
internal static class ProfileWriteLock
{
    public const string Namespace = "user-profile-upsert";

    public static Guid KeyFor(string sub) => new(SHA256.HashData(Encoding.UTF8.GetBytes(sub)).AsSpan(0, 16));
}
