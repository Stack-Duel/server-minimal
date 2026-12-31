namespace StackDuel.Server.Platform.Messaging;

internal static class MessagingExtensions
{
    private const string TransportKey = "MessageBus:Transport";

    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration) =>
        configuration[TransportKey]?.ToUpperInvariant() switch
        {
            "RABBITMQ" => services.AddSingleton<IMessageBus, RabbitMqMessageBus>(),
            "AZURESERVICEBUS" => services.AddSingleton<IMessageBus, AzureServiceBusMessageBus>(),
            var transport => throw new InvalidOperationException(
                $"{TransportKey} must be RabbitMQ or AzureServiceBus, not '{transport}'."
            ),
        };
}
