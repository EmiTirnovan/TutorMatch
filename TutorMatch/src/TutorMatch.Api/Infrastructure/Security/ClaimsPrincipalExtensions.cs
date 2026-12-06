using System.Security.Claims;

namespace TutorMatch.Api.Infrastructure.Security;

public static class ClaimsPrincipalExtensions
{
    public const string TestFallbackAuthType = "TestFallback";

    public static bool IsTestFallback(this ClaimsPrincipal? principal)
    {
        return string.Equals(principal?.Identity?.AuthenticationType, TestFallbackAuthType, StringComparison.Ordinal);
    }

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
    /// Returns true if the caller is authorized to act on behalf of <paramref name="resourceOwnerId"/>.
    /// Legacy in-memory TestServer integration tests using TestFallback are permitted;
    /// all real JWT-authenticated callers must strictly match their own user ID.
    /// </summary>
    public static bool CanAccessResource(this ClaimsPrincipal? principal, Guid resourceOwnerId)
    {
        if (principal.IsTestFallback())
        {
            return true;
        }

        var authenticatedUserId = principal.GetUserId();
        return authenticatedUserId.HasValue && authenticatedUserId.Value == resourceOwnerId;
    }
}
