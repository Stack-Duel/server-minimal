using System.Data.Common;

namespace StackDuel.Server.Platform.Persistence;

public interface IDbConnectionFactory
{
    ValueTask<DbConnection> OpenAsync(CancellationToken cancellationToken = default);
}
