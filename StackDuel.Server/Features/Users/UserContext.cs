using System.Security.Claims;

namespace StackDuel.Server.Features.Users;

public sealed class UserContext(ClaimsPrincipal? principal)
{
    public string? Sub => principal?.FindFirst("sub")?.Value;

    public bool IsAuthenticated => principal?.Identity?.IsAuthenticated == true;

    public bool HasSubject => !string.IsNullOrWhiteSpace(Sub);
}
