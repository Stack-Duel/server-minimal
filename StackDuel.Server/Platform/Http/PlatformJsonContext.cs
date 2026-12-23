using System.Text.Json.Serialization;
using Ardalis.Result;
using Microsoft.AspNetCore.Mvc;

namespace StackDuel.Server.Platform.Http;

[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(ValidationProblemDetails))]
[JsonSerializable(typeof(IEnumerable<ValidationError>))]
internal sealed partial class PlatformJsonContext : JsonSerializerContext;
