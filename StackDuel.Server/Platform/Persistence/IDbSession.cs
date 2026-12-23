using System.Data.Common;

namespace StackDuel.Server.Platform.Persistence;

public interface IDbSession
{
    DbTransaction? Transaction { get; }

    ValueTask<DbConnection> GetConnectionAsync(CancellationToken cancellationToken = default);
}
