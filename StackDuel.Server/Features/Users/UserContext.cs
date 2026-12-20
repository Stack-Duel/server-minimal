using System.Security.Claims;

namespace StackDuel.Server.Features.Users;

/// <summary>Identity information for the current request, sourced only from the validated access token.</summary>
public sealed class UserContext(ClaimsPrincipal? principal)
{
    public string? Sub => principal?.FindFirst("sub")?.Value;

    public bool IsAuthenticated => principal?.Identity?.IsAuthenticated == true;

    public bool HasSubject => !string.IsNullOrWhiteSpace(Sub);
}
