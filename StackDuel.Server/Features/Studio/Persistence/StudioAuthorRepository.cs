using Dapper;
using StackDuel.Server.Features.Users;
using StackDuel.Server.Features.Users.Persistence;
using StackDuel.Server.Platform.Persistence;

namespace StackDuel.Server.Features.Studio.Persistence;

internal sealed class StudioAuthorRepository(IDbSession session, PermissionRepository permissions)
{
    public async Task<StudioAuthor?> FindAsync(string sub, CancellationToken cancellationToken)
    {
        var codes = await permissions.GetAsync(sub, cancellationToken);
        bool canManage = codes.Contains(PermissionCodes.ManageProblems);

        if (!canManage && !codes.Contains(PermissionCodes.CreateProblems))
            return null;

        var connection = await session.GetConnectionAsync(cancellationToken);
        Guid id = await connection.QuerySingleAsync<Guid>(
            "select id from users where sub = @sub",
            new { sub },
            session.Transaction
        );

        return new StudioAuthor(id, canManage);
    }
}
