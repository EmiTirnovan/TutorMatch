using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Analytics.GetTutorAnalytics;
using Xunit;

namespace TutorMatch.Tests.Features.Analytics;

public class GetTutorAnalyticsQueryHandlerTests : IDisposable
{
    private readonly AnalyticsTestData _data = new();
    private readonly GetTutorAnalyticsQueryHandler _handler;

    public GetTutorAnalyticsQueryHandlerTests()
    {
        _handler = new GetTutorAnalyticsQueryHandler(_data.Context, new FakeTimeProvider(AnalyticsTestData.Now));
    }

    public void Dispose() => _data.Dispose();

    [Fact]
    public async Task Given_30dPeriod_When_Handling_Then_KpisAreExact()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "30d"));

        result.IsSuccess.Should().BeTrue();
        var kpis = result.Value.Kpis;
        kpis.TotalSessions.Should().Be(5);
        kpis.CompletedSessions.Should().Be(3);
        kpis.UpcomingSessions.Should().Be(1);
        kpis.CancelledSessions.Should().Be(0);
        kpis.LateCancelledSessions.Should().Be(1);
        kpis.CompletionRatePercent.Should().Be(75);
        kpis.TotalHoursTaught.Should().Be(4);
        kpis.EstimatedEarnings.Should().Be(400m);
        kpis.TotalDonationsReceived.Should().Be(0m);
        kpis.UniqueStudentsCount.Should().Be(2);
        kpis.AverageRating.Should().Be(3.5);
        kpis.RatingsCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_AllPeriod_When_Handling_Then_IncludesOlderSessionsAndRatings()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "all"));

        var kpis = result.Value.Kpis;
        kpis.TotalSessions.Should().Be(6);
        kpis.CompletedSessions.Should().Be(4);
        kpis.CompletionRatePercent.Should().Be(80);
        kpis.EstimatedEarnings.Should().Be(500m);
        kpis.RatingsCount.Should().Be(3);
        kpis.AverageRating.Should().Be(3.67);
    }

    [Fact]
    public async Task Given_Ratings_When_Handling_Then_DistributionHasAllFiveStars()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "30d"));

        result.Value.RatingDistribution.Select(r => (r.Stars, r.Count))
            .Should().Equal((1, 0), (2, 1), (3, 0), (4, 0), (5, 1));
    }

    [Fact]
    public async Task Given_Sessions_When_Handling_Then_SeriesSumsMatchCompletedTotals()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "30d"));

        var series = result.Value.SessionsAndEarningsOverTime;
        series.Sum(p => p.CompletedSessions).Should().Be(3);
        series.Sum(p => p.HoursTaught).Should().Be(4);
        series.Sum(p => p.EstimatedEarnings).Should().Be(400m);
        series[^1].Label.Should().Be("2026-06-15");
        series[^1].CompletedSessions.Should().Be(0);
    }

    [Fact]
    public async Task Given_Sessions_When_Handling_Then_TopStudentsAreSortedDescending()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "30d"));

        var students = result.Value.TopStudents;
        students.Should().HaveCount(2);
        students[0].StudentId.Should().Be(_data.Ana.Id);
        students[0].StudentName.Should().Be("Ana Student");
        students[0].SessionsCount.Should().Be(4);
        students[0].CompletedCount.Should().Be(2);
        students[0].TotalHours.Should().Be(3);
        students[1].StudentId.Should().Be(_data.Bob.Id);
        students[1].SessionsCount.Should().Be(1);
        students[1].LastSessionAt.Should().Be(AnalyticsTestData.Now.AddDays(-1));
    }

    [Fact]
    public async Task Given_Sessions_When_Handling_Then_TypeAndStatusDistributionsAreReturned()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "30d"));

        result.Value.BySessionType.Single(t => t.Type == "Physical").Count.Should().Be(1);
        result.Value.BySessionType.Single(t => t.Type == "Online").Count.Should().Be(4);
        result.Value.ByStatus.Single(s => s.Status == "Completed").Count.Should().Be(3);
    }

    [Fact]
    public async Task Given_TutorWithoutSessions_When_Handling_Then_ReturnsEmptyDashboard()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Idle.Id, "90d"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Kpis.TotalSessions.Should().Be(0);
        result.Value.Kpis.CompletionRatePercent.Should().Be(0);
        result.Value.Kpis.AverageRating.Should().BeNull();
        result.Value.TopStudents.Should().BeEmpty();
        result.Value.RatingDistribution.Should().OnlyContain(r => r.Count == 0);
    }

    [Fact]
    public async Task Given_UnknownTutor_When_Handling_Then_ReturnsNotFound()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(Guid.NewGuid(), "30d"));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Given_InvalidPeriod_When_Handling_Then_ReturnsValidationError()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(_data.Alpha.Id, "1y"));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Given_EmptyTutorId_When_Handling_Then_ReturnsValidationError()
    {
        var result = await _handler.HandleAsync(new GetTutorAnalyticsQuery(Guid.Empty, "30d"));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }
}
