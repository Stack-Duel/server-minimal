using System.Text.Json.Serialization;
using StackDuel.Server.Platform.Pagination;

namespace StackDuel.Server.Features.Problems.Contracts;

[JsonSerializable(typeof(PageResult<ProblemListItem>))]
[JsonSerializable(typeof(ProblemListItem))]
[JsonSerializable(typeof(ProblemDetail))]
[JsonSerializable(typeof(DateTime?))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(bool))]
internal sealed partial class ProblemJsonContext : JsonSerializerContext;
