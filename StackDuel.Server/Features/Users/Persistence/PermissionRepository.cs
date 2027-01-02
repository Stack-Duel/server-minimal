using Dapper;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Users.Persistence;

internal sealed class PermissionRepository(IDbSession session)
{
    public async Task<IReadOnlyList<string>> GetAsync(string sub, CancellationToken cancellationToken)
    {
        var connection = await session.GetConnectionAsync(cancellationToken);

        var codes = await connection.QueryAsync<string>(
            """
            select distinct p.code
            from users u
            join groups g
                on g.name = 'default-user'
                or exists (select 1 from user_groups ug where ug.user_id = u.id and ug.group_id = g.id)
            join group_roles gr on gr.group_id = g.id
            join role_permissions rp on rp.role_id = gr.role_id
            join permissions p on p.id = rp.permission_id
            where u.sub = @sub
            order by p.code
            """,
            new { sub },
            session.Transaction
        );

        return [.. codes];
    }
}
