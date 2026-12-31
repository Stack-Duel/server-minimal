using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using StackDuel.Server.Features.Submissions.Messages;

namespace StackDuel.Server.Platform.Messaging;

[JsonSerializable(typeof(SubmissionCreatedMessage))]
[JsonSerializable(typeof(SubmissionJobContinuationMessage))]
internal sealed partial class MessageJsonContext : JsonSerializerContext;

internal static class MessageSerializer
{
    public static byte[] Serialize<T>(T message)
        where T : class, IMessage => JsonSerializer.SerializeToUtf8Bytes(message, TypeInfo<T>());

    public static T? TryDeserialize<T>(ReadOnlySpan<byte> body)
        where T : class, IMessage
    {
        try
        {
            return JsonSerializer.Deserialize(body, TypeInfo<T>());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonTypeInfo<T> TypeInfo<T>() => MessageJsonContext.Default.Options.GetTypeInfo<T>();
}
