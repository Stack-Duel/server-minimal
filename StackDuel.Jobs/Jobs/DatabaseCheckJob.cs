using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace StackDuel.Jobs.Jobs;

internal sealed partial class DatabaseCheckJob(IConfiguration configuration, ILogger<DatabaseCheckJob> logger) : IJob
{
    public string Name => "database-check";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings__DefaultConnection is not configured.");

        await using NpgsqlConnection connection = new(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using NpgsqlCommand command = new("select version()", connection);
        object? version = await command.ExecuteScalarAsync(cancellationToken);

        LogConnected(logger, connection.Database, connection.Host, version);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to {Database} on {Host} running {Version}.")]
    private static partial void LogConnected(ILogger logger, string database, string? host, object? version);
}
