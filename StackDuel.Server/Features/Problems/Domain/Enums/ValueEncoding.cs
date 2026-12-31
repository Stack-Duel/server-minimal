using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Problems.Domain.Enums;

[JsonConverter(typeof(JsonStringEnumConverter<ValueEncoding>))]
public enum ValueEncoding
{
    Properties,
    LinkedList,
    BinaryTree,
    Graph,
}
