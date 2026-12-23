using Npgsql;
using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Users.Domain.Factories;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Platform.Persistence;

public static class PersistenceExtensions
{
    public const string ConnectionStringName = "DefaultConnection";

    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        string connectionString = RequireConnectionString(configuration);

        services.AddSingleton(_ => new NpgsqlDataSourceBuilder(connectionString).Build());
        services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();

        services.AddScoped<DbSession>();
        services.AddScoped<IDbSession>(provider => provider.GetRequiredService<DbSession>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<DbSession>());

        services.AddScoped<IAdvisoryLockService, AdvisoryLockService>();

        services.AddScoped<UserReadRepository>();
        services.AddScoped<UserWriteRepository>();
        services.AddSingleton<UserFactory>();

        return services;
    }

    private static string RequireConnectionString(IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString(ConnectionStringName)?.Trim();

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Configuration value 'ConnectionStrings:{ConnectionStringName}' is required."
            );
        }

        return connectionString;
    }
}
