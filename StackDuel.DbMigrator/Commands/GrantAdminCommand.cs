using System.CommandLine;
using Npgsql;
using Spectre.Console;
using StackDuel.DbMigrator.Infrastructure;

namespace StackDuel.DbMigrator.Commands;

internal static class GrantAdminCommand
{
    private const string ActorUsername = "cli:data";
    private const string Action = "user.groups.admin-granted";

    public static Command Create()
    {
        Argument<string> username = new("username") { Description = "Username of an existing user." };

        Command command = new("grant-admin", "Add an existing user to the admin group.");
        command.Arguments.Add(username);
        command.Options.Add(SharedOptions.Connection);

        command.SetAction(
            async (parseResult, cancellationToken) =>
            {
                string name = parseResult.GetRequiredValue(username);
                string connectionString = ConnectionStringResolver.Resolve(
                    parseResult.GetValue(SharedOptions.Connection)
                );

                await using NpgsqlConnection connection = new(connectionString);
                await connection.OpenAsync(cancellationToken);

                var userId = await FindUserIdAsync(connection, name, cancellationToken);
                if (!userId.HasValue)
                {
                    AnsiConsole.MarkupLine($"[red]No user found with username '{Markup.Escape(name)}'.[/]");
                    return UpgradeRunner.Failure;
                }

                var groupId = await FindAdminGroupIdAsync(connection, cancellationToken);
                if (!groupId.HasValue)
                {
                    AnsiConsole.MarkupLine(
                        $"""
                        [red]The '{WellKnownAuthorization.AdminGroup}' group does not exist.[/]
                        Run migrate first so the reference data is in place.
                        """
                    );
                    return UpgradeRunner.Failure;
                }

                await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

                if (!await AddToGroupAsync(connection, userId.Value, groupId.Value, cancellationToken))
                {
                    AnsiConsole.MarkupLine($"[grey]'{Markup.Escape(name)}' is already in the admin group.[/]");
                    return UpgradeRunner.Success;
                }

                await RecordAuditEntryAsync(connection, userId.Value, cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                AnsiConsole.MarkupLine($"[green]Granted the admin group to '{Markup.Escape(name)}'.[/]");

                return UpgradeRunner.Success;
            }
        );

        return command;
    }

    private static async Task<Guid?> FindUserIdAsync(
        NpgsqlConnection connection,
        string username,
        CancellationToken cancellationToken
    )
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM users WHERE username = @username";
        command.Parameters.AddWithValue("username", username);

        return await command.ExecuteScalarAsync(cancellationToken) as Guid?;
    }

    private static async Task<Guid?> FindAdminGroupIdAsync(
        NpgsqlConnection connection,
        CancellationToken cancellationToken
    )
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM groups WHERE name = @name";
        command.Parameters.AddWithValue("name", WellKnownAuthorization.AdminGroup);

        return await command.ExecuteScalarAsync(cancellationToken) as Guid?;
    }

    private static async Task<bool> AddToGroupAsync(
        NpgsqlConnection connection,
        Guid userId,
        Guid groupId,
        CancellationToken cancellationToken
    )
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO user_groups (user_id, group_id)
            VALUES (@userId, @groupId)
            ON CONFLICT DO NOTHING
            """;
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("groupId", groupId);

        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    private static async Task RecordAuditEntryAsync(
        NpgsqlConnection connection,
        Guid userId,
        CancellationToken cancellationToken
    )
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO audit_log_entries (id, actor_user_id, actor_username, action, target_type, target_id, created_at)
            VALUES (@id, NULL, @actor, @action, 'user', @targetId, now())
            """;
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("actor", ActorUsername);
        command.Parameters.AddWithValue("action", Action);
        command.Parameters.AddWithValue("targetId", userId.ToString());

        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
