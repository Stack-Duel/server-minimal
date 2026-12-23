using Dapper;
using StackDuel.Server.Features.Users.Domain.Entities;
using StackDuel.Server.Features.Users.Domain.Factories;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Users.Persistence;

internal sealed class UserWriteRepository(IDbSession session, UserFactory factory)
{
    public async Task<User?> FindBySubAsync(string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        RehydrateUserParams? state = await connection.QuerySingleOrDefaultAsync<RehydrateUserParams>(
            """
            select id, username, sub, bio, image_url, tenant,
                   username_last_changed_at, created_at, setup_completed_at, is_private
            from users
            where sub = @sub
            """,
            new { sub },
            session.Transaction
        );

        return state is null ? null : factory.Rehydrate(state);
    }

    public async Task AddAsync(User user, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            insert into users (
                id, sub, username, bio, image_url, tenant,
                username_last_changed_at, created_at, setup_completed_at, is_private
            )
            values (
                @Id, @Sub, @Username, @Bio, @ImageUrl, @Tenant,
                @UsernameLastChangedAt, @CreatedAt, @SetupCompletedAt, @IsPrivate
            )
            """,
            ToParameters(user),
            session.Transaction
        );
    }

    public async Task UpdateAsync(User user, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        await connection.ExecuteAsync(
            """
            update users
            set username = @Username,
                bio = @Bio,
                image_url = @ImageUrl,
                tenant = @Tenant,
                username_last_changed_at = @UsernameLastChangedAt,
                setup_completed_at = @SetupCompletedAt,
                is_private = @IsPrivate
            where id = @Id
            """,
            ToParameters(user),
            session.Transaction
        );
    }

    private static RehydrateUserParams ToParameters(User user) =>
        new(
            user.Id,
            user.Username.Value,
            user.Sub,
            user.Bio?.Value,
            user.ImageUrl?.Value,
            user.Tenant,
            user.UsernameLastChangedAt,
            user.CreatedAt,
            user.SetupCompletedAt,
            user.IsPrivate
        );
}
