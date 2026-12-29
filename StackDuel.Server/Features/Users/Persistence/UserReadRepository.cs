using Dapper;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Users.Persistence;

internal sealed class UserReadRepository(IDbSession session)
{
    private const string ProfileSql = """
        select username, bio, image_url, is_private, created_at, username_last_changed_at, setup_completed_at
        from users
        """;

    private const string ProfileBySubSql = $"""
        {ProfileSql}
        where sub = @sub
        """;

    private const string ProfileByUsernameSql = $"""
        {ProfileSql}
        where lower(username) = lower(@username)
        """;

    public async Task<UserProfile?> FindProfileBySubAsync(string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<UserProfile>(
            ProfileBySubSql,
            new { sub },
            session.Transaction
        );
    }

    public async Task<UserProfile?> FindProfileByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<UserProfile>(
            ProfileByUsernameSql,
            new { username },
            session.Transaction
        );
    }
}
