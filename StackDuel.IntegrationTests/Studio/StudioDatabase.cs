using Dapper;
using Npgsql;
using StackDuel.IntegrationTests.Users;

namespace StackDuel.IntegrationTests.Studio;

internal static class StudioDatabase
{
    public static async Task<Guid> AddAdminAsync(
        PostgresFixture postgres,
        string sub,
        string username,
        CancellationToken cancellationToken
    )
    {
        Guid id = await UserDatabase.InsertAsync(postgres, new SeedUser(sub, username), cancellationToken);
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(
            "insert into user_groups (user_id, group_id) select @id, id from groups where name = 'admin'",
            new { id }
        );

        return id;
    }

    public static async Task<Guid> AddAuthorAsync(
        PostgresFixture postgres,
        string sub,
        string username,
        CancellationToken cancellationToken
    )
    {
        Guid id = await UserDatabase.InsertAsync(postgres, new SeedUser(sub, username), cancellationToken);
        Guid groupId = Guid.CreateVersion7();
        Guid roleId = Guid.CreateVersion7();
        string name = $"author-{username}";
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(
            """
            insert into groups (id, name) values (@groupId, @name);
            insert into roles (id, name) values (@roleId, @name);
            insert into group_roles (group_id, role_id) values (@groupId, @roleId);
            insert into role_permissions (role_id, permission_id)
            select @roleId, id from permissions where code = 'studio:problem:create';
            insert into user_groups (user_id, group_id) values (@id, @groupId);
            """,
            new
            {
                id,
                groupId,
                roleId,
                name,
            }
        );

        return id;
    }

    public static async Task SetAuthorAsync(PostgresFixture postgres, Guid problemId, string username)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(
            "update problems set created_by = (select id from users where username = @username) where id = @problemId",
            new { problemId, username }
        );
    }

    public static async Task SetStatusAsync(PostgresFixture postgres, Guid problemId, short status)
    {
        await using NpgsqlConnection connection = new(postgres.ConnectionString);
        await connection.ExecuteAsync(
            "update problems set status = @status where id = @problemId",
            new { problemId, status }
        );
    }
}
