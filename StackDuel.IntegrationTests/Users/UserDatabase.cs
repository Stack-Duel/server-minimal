using Dapper;
using Npgsql;

[module: DapperAot]

namespace StackDuel.IntegrationTests.Users;

internal sealed record StoredUser(
    Guid Id,
    string Username,
    string Sub,
    string? Bio,
    string? ImageUrl,
    DateTime? UsernameLastChangedAt,
    bool IsPrivate
);

internal static class UserDatabase
{
    public static async Task<Guid> InsertAsync(
        PostgresFixture postgres,
        string sub,
        string username,
        string? bio = null,
        string? imageUrl = null,
        bool isPrivate = false,
        DateTime? usernameLastChangedAt = null,
        CancellationToken cancellationToken = default
    )
    {
        Guid id = Guid.CreateVersion7();

        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            insert into users (id, sub, username, bio, image_url, username_last_changed_at, created_at, is_private)
            values (@id, @sub, @username, @bio, @imageUrl, @usernameLastChangedAt, now(), @isPrivate)
            """,
            new
            {
                id,
                sub,
                username,
                bio,
                imageUrl,
                usernameLastChangedAt,
                isPrivate,
            }
        );

        return id;
    }

    public static async Task<StoredUser?> FindAsync(
        PostgresFixture postgres,
        string sub,
        CancellationToken cancellationToken = default
    )
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<StoredUser>(
            """
            select id, username, sub, bio, image_url, username_last_changed_at, is_private
            from users
            where sub = @sub
            """,
            new { sub }
        );
    }
}
