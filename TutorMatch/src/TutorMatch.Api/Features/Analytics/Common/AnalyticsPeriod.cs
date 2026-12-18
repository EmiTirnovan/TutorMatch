namespace TutorMatch.Api.Features.Analytics.Common;

public enum AnalyticsGranularity
{
    Week,
    Month
}

/// <summary>
/// Reporting window requested by the dashboard: 30d / 90d (weekly buckets), 12m / all (monthly buckets).
/// </summary>
public sealed record AnalyticsPeriod(string Code, DateTime? FromUtc, AnalyticsGranularity Granularity)
{
    public const string Default = "30d";
    public const string AllowedValues = "30d, 90d, 12m, all";

    public static bool TryParse(string? value, DateTime nowUtc, out AnalyticsPeriod period)
    {
        var code = string.IsNullOrWhiteSpace(value) ? Default : value.Trim().ToLowerInvariant();

        AnalyticsPeriod? parsed = code switch
        {
            "30d" => new AnalyticsPeriod(code, nowUtc.AddDays(-30), AnalyticsGranularity.Week),
            "90d" => new AnalyticsPeriod(code, nowUtc.AddDays(-90), AnalyticsGranularity.Week),
            "12m" => new AnalyticsPeriod(code, nowUtc.AddMonths(-12), AnalyticsGranularity.Month),
            "all" => new AnalyticsPeriod(code, null, AnalyticsGranularity.Month),
            _ => null
        };

        period = parsed ?? new AnalyticsPeriod(code, null, AnalyticsGranularity.Month);
        return parsed is not null;
    }
}
