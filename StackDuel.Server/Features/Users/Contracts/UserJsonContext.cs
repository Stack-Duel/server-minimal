using System.Text.Json.Serialization;

namespace StackDuel.Server.Features.Users.Contracts;

[JsonSerializable(typeof(UpsertMyProfileRequest))]
[JsonSerializable(typeof(UpdateMyVisibilityRequest))]
[JsonSerializable(typeof(UpdateMyLanguagesRequest))]
[JsonSerializable(typeof(PublicUserProfile))]
[JsonSerializable(typeof(MyUserProfile))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
internal sealed partial class UserJsonContext : JsonSerializerContext;
