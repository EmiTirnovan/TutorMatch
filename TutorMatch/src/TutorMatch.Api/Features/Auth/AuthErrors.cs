using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Auth;

public static class AuthErrors
{
    public const string AccountSuspendedCode = "Auth.AccountSuspended";

    public static Error AccountSuspended() =>
        Error.Forbidden(
            AccountSuspendedCode,
            "This account has been suspended. Please contact support if you believe this is a mistake.");
}
