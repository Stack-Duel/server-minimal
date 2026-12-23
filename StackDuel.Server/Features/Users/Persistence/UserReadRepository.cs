using Dapper;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Users.Persistence;

internal sealed class UserReadRepository(IDbSession session)
{
    public async Task<MyUserProfile?> FindMyProfileAsync(string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<MyUserProfile>(
            """
            select username, bio, image_url, is_private, created_at
            from users
            where sub = @sub
            """,
            new { sub },
            session.Transaction
        );
    }

    public async Task<PublicUserProfile?> FindPublicProfileAsync(string username, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<PublicUserProfile>(
            """
            select username, bio, image_url, created_at
            from users
            where lower(username) = lower(@username)
              and is_private = false
            """,
            new { username },
            session.Transaction
        );
    }
}
