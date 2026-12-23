using Dapper;
using Npgsql;

[module: DapperAot]

namespace StackDuel.IntegrationTests.Users;

internal sealed record SeedUser(string Sub, string Username)
{
    public string? Bio { get; init; }

    public string? ImageUrl { get; init; }

    public bool IsPrivate { get; init; }

    public DateTime? UsernameLastChangedAt { get; init; }
}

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
        SeedUser user,
        CancellationToken cancellationToken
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
                user.Sub,
                user.Username,
                user.Bio,
                user.ImageUrl,
                user.UsernameLastChangedAt,
                user.IsPrivate,
            }
        );

        return id;
    }

    public static async Task<StoredUser?> FindAsync(
        PostgresFixture postgres,
        string sub,
        CancellationToken cancellationToken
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
