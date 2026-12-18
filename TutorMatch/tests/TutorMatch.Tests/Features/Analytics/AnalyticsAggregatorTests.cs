using FluentAssertions;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Features.Analytics.Common;
using Xunit;

namespace TutorMatch.Tests.Features.Analytics;

public class AnalyticsAggregatorTests
{
    private static readonly DateTime Now = new(2026, 6, 17, 9, 0, 0, DateTimeKind.Utc); // Wednesday

    private static AnalyticsSessionRow Row(SessionStatus status, double startOffsetHours, double hours = 1, decimal rate = 10m) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "P", rate, status, SessionType.Online,
            Now.AddHours(startOffsetHours), Now.AddHours(startOffsetHours + hours), null);

    [Theory]
    [InlineData("30d", "Week")]
    [InlineData("90d", "Week")]
    [InlineData("12m", "Month")]
    [InlineData("all", "Month")]
    [InlineData(" 12M ", "Month")]
    public void Given_ValidPeriod_When_Parsing_Then_GranularityMatches(string value, string granularity)
    {
        AnalyticsPeriod.TryParse(value, Now, out var period).Should().BeTrue();
        period.Granularity.ToString().Should().Be(granularity);
    }

    [Fact]
    public void Given_AllPeriod_When_Parsing_Then_HasNoLowerBound()
    {
        AnalyticsPeriod.TryParse("all", Now, out var period);
        period.FromUtc.Should().BeNull();
    }

    [Fact]
    public void Given_Date_When_ComputingWeekBucket_Then_StartsOnMonday()
    {
        AnalyticsAggregator.BucketStart(Now, AnalyticsGranularity.Week)
            .Should().Be(new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc));
        AnalyticsAggregator.BucketStart(new DateTime(2026, 6, 21, 23, 0, 0, DateTimeKind.Utc), AnalyticsGranularity.Week)
            .Should().Be(new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_Date_When_ComputingMonthBucket_Then_StartsOnFirstDay()
    {
        AnalyticsAggregator.BucketStart(Now, AnalyticsGranularity.Month)
            .Should().Be(new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void Given_OnlyUpcomingSessions_When_ComputingCompletionRate_Then_ReturnsZero()
    {
        var rows = new[] { Row(SessionStatus.Booked, 5) };
        AnalyticsAggregator.CompletionRatePercent(rows, Now).Should().Be(0);
    }

    [Fact]
    public void Given_PastBookedSession_When_ComputingCompletionRate_Then_CountsAsNotCompleted()
    {
        var rows = new[]
        {
            Row(SessionStatus.Completed, -10),
            Row(SessionStatus.Completed, -20),
            Row(SessionStatus.Booked, -5)
        };

        AnalyticsAggregator.CompletionRatePercent(rows, Now).Should().Be(66.67);
    }

    [Fact]
    public void Given_CompletedSessions_When_ComputingValue_Then_UsesHoursTimesRate()
    {
        var rows = new[]
        {
            Row(SessionStatus.Completed, -10, 1.5, 40m),
            Row(SessionStatus.Completed, -30, 0.5, 100m),
            Row(SessionStatus.Cancelled, -50, 2, 100m)
        };

        AnalyticsAggregator.CompletedValue(rows).Should().Be(110m);
        AnalyticsAggregator.CompletedHours(rows).Should().Be(2);
    }

    [Fact]
    public void Given_SubjectsWithDifferentCasing_When_Grouping_Then_TheyAreMerged()
    {
        var rows = new[]
        {
            Row(SessionStatus.Completed, -1) with { Subject = "Math" },
            Row(SessionStatus.Completed, -2) with { Subject = "math " },
            Row(SessionStatus.Completed, -3) with { Subject = "Art" },
            Row(SessionStatus.Completed, -4) with { Subject = " " }
        };

        AnalyticsAggregator.TopSubjects(rows).Select(s => (s.Subject, s.Count))
            .Should().Equal(("Math", 2), ("Art", 1));
    }

    [Fact]
    public void Given_TiedPartners_When_Sorting_Then_CompletedCountBreaksTie()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var rows = new[]
        {
            Row(SessionStatus.Cancelled, -1) with { PartnerId = a, PartnerName = "A" },
            Row(SessionStatus.Completed, -2) with { PartnerId = b, PartnerName = "B" }
        };

        var partners = AnalyticsAggregator.Partners(rows, Array.Empty<AnalyticsRatingRow>(), Now);

        partners.Select(p => p.PartnerId).Should().Equal(b, a);
        partners[0].AverageRating.Should().BeNull();
    }

    [Fact]
    public void Given_PartnerWithOnlyFutureSessions_When_Aggregating_Then_LastSessionIsNull()
    {
        var rows = new[] { Row(SessionStatus.Booked, 24) };

        AnalyticsAggregator.Partners(rows, Array.Empty<AnalyticsRatingRow>(), Now)
            .Single().LastSessionAt.Should().BeNull();
    }
}
