using Npgsql;
using StackDuel.Kernel.Domain;
using StackDuel.Server.Features.Languages.Persistence;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Features.Studio.Persistence;
using StackDuel.Server.Features.Submissions.Persistence;
using StackDuel.Server.Features.Users.Domain.Factories;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Platform.Persistence;

public static class PersistenceExtensions
{
    public const string ConnectionStringName = "DefaultConnection";

    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddSingleton(static provider =>
            new NpgsqlDataSourceBuilder(RequireConnectionString(provider.GetRequiredService<IConfiguration>()))
                .ConfigureTracing(static tracing => tracing.EnableFirstResponseEvent(false))
                .Build()
        );
        services.AddSingleton<IDbConnectionFactory, NpgsqlConnectionFactory>();

        services.AddHostedService<PersistenceConfigurationStartupCheck>();

        services.AddScoped<DbSession>();
        services.AddScoped<IDbSession>(provider => provider.GetRequiredService<DbSession>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<DbSession>());

        services.AddScoped<IAdvisoryLockService, AdvisoryLockService>();

        services.AddScoped<ProblemReadRepository>();
        services.AddScoped<ProblemSetupReadRepository>();

        services.AddScoped<LanguageReadRepository>();

        services.AddScoped<SubmissionRepository>();
        services.AddScoped<SubmissionReadRepository>();
        services.AddScoped<SubmissionHistoryRepository>();

        services.AddScoped<StudioAuthorRepository>();
        services.AddScoped<StudioProblemRepository>();

        services.AddScoped<PermissionRepository>();
        services.AddScoped<UserReadRepository>();
        services.AddScoped<UserLanguageRepository>();
        services.AddScoped<UserWriteRepository>();
        services.AddSingleton<UserFactory>();

        return services;
    }

    internal static string RequireConnectionString(IConfiguration configuration)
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

internal sealed class PersistenceConfigurationStartupCheck(IConfiguration configuration) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        PersistenceExtensions.RequireConnectionString(configuration);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
