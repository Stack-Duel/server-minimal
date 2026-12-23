namespace StackDuel.Server.Platform.Http;

public static class ApiVersions
{
    public const string V1 = "v1";

    public static RouteGroupBuilder MapApiGroup(this IEndpointRouteBuilder endpoints, string version = V1) =>
        endpoints.MapGroup($"/api/{version}");
}
