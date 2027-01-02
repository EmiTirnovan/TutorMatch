using System.Text.RegularExpressions;

namespace TutorMatch.Api.Domain.Common;

public static partial class InputSanitizer
{
    public const int MaxNameLength = 200;
    public const int MaxBioLength = 2000;
    public const int MaxNotesLength = 1000;
    public const int MaxSubjectLength = 200;
    public const int MaxLocationNameLength = 200;
    public const int MaxSuspensionReasonLength = 500;
    public const int MinReportDescriptionLength = 10;
    public const int MaxReportDescriptionLength = 1000;
    public const int MaxAdminNotesLength = 1000;

    [GeneratedRegex(@"<\s*/?\s*(script|iframe|object|embed|svg|img|style|link|meta|form)\b|javascript\s*:|on\w+\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DangerousMarkupRegex();

    public static string ValidateAndSanitizeRequired(string? value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException($"{fieldName} cannot be empty.", fieldName);
        }

        return ValidateAndSanitize(value, fieldName, maxLength)!;
    }

    public static string? ValidateAndSanitizeOptional(string? value, string fieldName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return ValidateAndSanitize(value, fieldName, maxLength);
    }

    private static string ValidateAndSanitize(string value, string fieldName, int maxLength)
    {
        var trimmed = value.Trim();

        // Reject null bytes or non-printable ASCII control characters (except \r, \n, \t)
        foreach (var ch in trimmed)
        {
            if (char.IsControl(ch) && ch is not '\r' and not '\n' and not '\t')
            {
                throw new ArgumentException($"{fieldName} contains invalid control characters.", fieldName);
            }
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"{fieldName} cannot exceed {maxLength} characters.", fieldName);
        }

        if (DangerousMarkupRegex().IsMatch(trimmed))
        {
            throw new ArgumentException($"{fieldName} contains disallowed HTML or script content.", fieldName);
        }

        return trimmed;
    }
}
