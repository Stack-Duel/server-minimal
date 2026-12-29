using Azure.Monitor.OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace StackDuel.Server.Platform.Telemetry;

internal static class TelemetryExtensions
{
    private const string ConnectionStringKey = "APPLICATIONINSIGHTS_CONNECTION_STRING";
    private const string ServiceName = "stackduel-api";
    private const string RequestSource = "Microsoft.AspNetCore";
    private const string DatabaseSource = "Npgsql";

    public static IServiceCollection AddTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        string? connectionString = configuration[ConnectionStringKey];

        if (string.IsNullOrWhiteSpace(connectionString))
            return services;

        services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName))
            .WithTracing(tracing =>
                tracing.AddSource(RequestSource, DatabaseSource).AddProcessor(new QueryStringRemovalProcessor())
            )
            .UseAzureMonitorExporter(options =>
            {
                options.ConnectionString = connectionString;
                options.EnablePerformanceCounters = false;
                options.EnableLiveMetrics = false;
            });

        return services;
    }
}
