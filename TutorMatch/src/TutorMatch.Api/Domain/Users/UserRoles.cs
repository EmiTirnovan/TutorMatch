namespace TutorMatch.Api.Domain.Users;

public static class UserRoles
{
    public const string Student = "Student";
    public const string Tutor = "Tutor";
    public const string Admin = "Admin";

    public static bool IsAdmin(string? role) =>
        string.Equals(role?.Trim(), Admin, StringComparison.OrdinalIgnoreCase);
}
