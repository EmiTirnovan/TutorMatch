using System.Security.Claims;

namespace TutorMatch.Api.Infrastructure.Security;

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal? principal)
    {
        var rawId = principal?.FindFirst("nameid")?.Value
            ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        return Guid.TryParse(rawId, out var userId) ? userId : null;
    }

    public static string? GetUserRole(this ClaimsPrincipal? principal)
    {
        return principal?.FindFirst("role")?.Value
            ?? principal?.FindFirst(ClaimTypes.Role)?.Value;
    }

    /// <summary>
    /// Returns true if the authenticated caller's JWT user ID strictly matches <paramref name="resourceOwnerId"/>.
    /// </summary>
    public static bool CanAccessResource(this ClaimsPrincipal? principal, Guid resourceOwnerId)
    {
        var authenticatedUserId = principal.GetUserId();
        return authenticatedUserId.HasValue && authenticatedUserId.Value == resourceOwnerId;
    }
}
