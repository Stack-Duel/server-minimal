using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using StackDuel.Server.Platform.Telemetry;

namespace StackDuel.Server.Tests.Platform.Telemetry;

public sealed class TelemetryExtensionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void AddTelemetry_WithoutConnectionString_RegistersNothing(string? connectionString)
    {
        ServiceCollection services = new();

        services.AddTelemetry(CreateConfiguration(connectionString));

        Assert.Empty(services);
    }

    [Fact]
    public void AddTelemetry_WithConnectionString_RegistersTracing()
    {
        ServiceCollection services = new();

        services.AddTelemetry(
            CreateConfiguration(
                "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://localhost/"
            )
        );

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetService<TracerProvider>());
    }

    private static IConfiguration CreateConfiguration(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection([new("APPLICATIONINSIGHTS_CONNECTION_STRING", connectionString)])
            .Build();
}
