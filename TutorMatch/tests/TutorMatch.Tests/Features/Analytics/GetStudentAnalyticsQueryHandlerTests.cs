using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Analytics.GetStudentAnalytics;
using Xunit;

namespace TutorMatch.Tests.Features.Analytics;

public class GetStudentAnalyticsQueryHandlerTests : IDisposable
{
    private readonly AnalyticsTestData _data = new();
    private readonly GetStudentAnalyticsQueryHandler _handler;

    public GetStudentAnalyticsQueryHandlerTests()
    {
        _handler = new GetStudentAnalyticsQueryHandler(_data.Context, new FakeTimeProvider(AnalyticsTestData.Now));
    }

    public void Dispose() => _data.Dispose();

    [Fact]
    public async Task Given_30dPeriod_When_Handling_Then_KpisOnlyCountSessionsInWindow()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, "30d"));

        result.IsSuccess.Should().BeTrue();
        var kpis = result.Value.Kpis;
        kpis.TotalSessions.Should().Be(6);
        kpis.CompletedSessions.Should().Be(3);
        kpis.UpcomingSessions.Should().Be(1);
        kpis.CancelledSessions.Should().Be(1);
        kpis.LateCancelledSessions.Should().Be(1);
        kpis.TotalHoursLearned.Should().Be(4.5);
        kpis.EstimatedTotalSpent.Should().Be(375m);
        kpis.UniqueTutorsCount.Should().Be(2);
        kpis.AverageRatingGiven.Should().Be(4);
        result.Value.Period.Should().Be("30d");
        result.Value.Granularity.Should().Be("Week");
    }

    [Fact]
    public async Task Given_90dPeriod_When_Handling_Then_OlderSessionsAreIncluded()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, "90d"));

        var kpis = result.Value.Kpis;
        kpis.TotalSessions.Should().Be(7);
        kpis.CompletedSessions.Should().Be(4);
        kpis.TotalHoursLearned.Should().Be(5.5);
        kpis.EstimatedTotalSpent.Should().Be(475m);
        kpis.AverageRatingGiven.Should().Be(4);
    }

    [Fact]
    public async Task Given_NoPeriod_When_Handling_Then_DefaultsTo30d()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, null));

        result.Value.Period.Should().Be("30d");
        result.Value.Kpis.TotalSessions.Should().Be(6);
    }

    [Fact]
    public async Task Given_AllPeriod_When_Handling_Then_UsesMonthlyBucketsFromFirstSession()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, "all"));

        result.Value.Granularity.Should().Be("Month");
        result.Value.SessionsOverTime.Select(p => p.Label).Should().Equal("2026-04", "2026-05", "2026-06");
        result.Value.SessionsOverTime.Sum(p => p.SessionsCount).Should().Be(6, "the future booked session is not plotted");
        result.Value.SessionsOverTime.Sum(p => p.Hours).Should().Be(5.5);
    }

    [Fact]
    public async Task Given_30dPeriod_When_Handling_Then_WeeklySeriesCoversWindowAndPastSessions()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, "30d"));

        var series = result.Value.SessionsOverTime;
        series.Should().HaveCount(6);
        series[0].Label.Should().Be("2026-05-11");
        series[^1].Label.Should().Be("2026-06-15");
        series.Sum(p => p.SessionsCount).Should().Be(5);
        series.Sum(p => p.CompletedCount).Should().Be(3);
        series.Sum(p => p.Hours).Should().Be(4.5);
    }

    [Fact]
    public async Task Given_Sessions_When_Handling_Then_DistributionsAreComplete()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, "30d"));

        result.Value.ByStatus.Should().BeEquivalentTo(new[]
        {
            new { Status = "Booked", Count = 1 },
            new { Status = "Cancelled", Count = 1 },
            new { Status = "LateCancelled", Count = 1 },
            new { Status = "Completed", Count = 3 }
        });
        result.Value.BySessionType.Should().BeEquivalentTo(new[]
        {
            new { Type = "Online", Count = 5 },
            new { Type = "Physical", Count = 1 }
        });
        result.Value.TopSubjects.Select(s => (s.Subject, s.Count))
            .Should().Equal(("Math", 2), ("Physics", 1));
    }

    [Fact]
    public async Task Given_Sessions_When_Handling_Then_TopTutorsAreSortedDescendingBySessions()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, "30d"));

        var tutors = result.Value.TopTutors;
        tutors.Should().HaveCount(2);

        tutors[0].TutorId.Should().Be(_data.Alpha.Id);
        tutors[0].TutorName.Should().Be("Alpha Tutor");
        tutors[0].SessionsCount.Should().Be(4);
        tutors[0].CompletedCount.Should().Be(2);
        tutors[0].TotalHours.Should().Be(3);
        tutors[0].LastSessionAt.Should().Be(AnalyticsTestData.Now.AddDays(-2));
        tutors[0].AverageRatingGiven.Should().Be(5);

        tutors[1].TutorId.Should().Be(_data.Beta.Id);
        tutors[1].SessionsCount.Should().Be(2);
        tutors[1].AverageRatingGiven.Should().Be(3);
    }

    [Fact]
    public async Task Given_StudentWithoutSessions_When_Handling_Then_ReturnsZeroedDashboard()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Newbie.Id, "12m"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Kpis.TotalSessions.Should().Be(0);
        result.Value.Kpis.TotalHoursLearned.Should().Be(0);
        result.Value.Kpis.EstimatedTotalSpent.Should().Be(0);
        result.Value.Kpis.AverageRatingGiven.Should().BeNull();
        result.Value.TopTutors.Should().BeEmpty();
        result.Value.TopSubjects.Should().BeEmpty();
        result.Value.ByStatus.Should().OnlyContain(s => s.Count == 0);
        result.Value.SessionsOverTime.Should().HaveCount(13).And.OnlyContain(p => p.SessionsCount == 0);
    }

    [Fact]
    public async Task Given_OtherStudentsSessions_When_Handling_Then_TheyAreNotCounted()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Bob.Id, "all"));

        result.Value.Kpis.TotalSessions.Should().Be(1);
        result.Value.Kpis.AverageRatingGiven.Should().Be(2);
        result.Value.TopTutors.Should().ContainSingle(t => t.TutorId == _data.Alpha.Id);
    }

    [Theory]
    [InlineData("7d")]
    [InlineData("forever")]
    public async Task Given_InvalidPeriod_When_Handling_Then_ReturnsValidationError(string period)
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(_data.Ana.Id, period));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Given_EmptyStudentId_When_Handling_Then_ReturnsValidationError()
    {
        var result = await _handler.HandleAsync(new GetStudentAnalyticsQuery(Guid.Empty, "30d"));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }
}
