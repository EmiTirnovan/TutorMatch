import {
  horizontalBarChart,
  ratingDistributionChart,
  sessionTypeDoughnut,
  statusDoughnut,
  studentSessionsChart,
  tutorSessionsAndEarningsChart,
} from '../../../src/app/features/analytics/analytics-charts';
import { formatBucketLabel, readChartPalette } from '../../../src/app/features/analytics/chart-theme';
import { studentAnalytics, tutorAnalytics } from './analytics-fixtures';

describe('analytics chart builders', () => {
  const palette = readChartPalette(null);

  it('Given_StudentSeries_When_Building_Then_CombinesSessionBarsAndHoursLine', () => {
    const data = studentAnalytics();
    const config = studentSessionsChart(data.sessionsOverTime, 'Week', palette);

    expect(config.type).toBe('bar');
    expect(config.data.labels).toEqual(['01 Jun', '08 Jun']);
    expect(config.data.datasets.map((d) => d.data)).toEqual([[2, 3], [1.5, 3]]);
    expect((config.data.datasets[1] as { type?: string }).type).toBe('line');
  });

  it('Given_TutorSeries_When_Building_Then_PlotsCompletedSessionsAndEarnings', () => {
    const data = tutorAnalytics();
    const config = tutorSessionsAndEarningsChart(data.sessionsAndEarningsOverTime, 'Week', palette);

    expect(config.data.datasets[0].data).toEqual([1, 2]);
    expect(config.data.datasets[1].data).toEqual([100, 300]);
  });

  it('Given_Statuses_When_BuildingDoughnut_Then_UsesReadableLabelsAndStatusColors', () => {
    const config = statusDoughnut(studentAnalytics().byStatus, palette);

    expect(config.type).toBe('doughnut');
    expect(config.data.labels).toEqual(['Booked', 'Cancelled', 'Late cancelled', 'Completed']);
    expect(config.data.datasets[0].backgroundColor).toEqual([
      palette.accent,
      palette.muted,
      palette.danger,
      palette.success,
    ]);
  });

  it('Given_SessionTypes_When_BuildingDoughnut_Then_LabelsOnlineAndInPerson', () => {
    const config = sessionTypeDoughnut(studentAnalytics().bySessionType, palette);

    expect(config.data.labels).toEqual(['Online', 'In person']);
    expect(config.data.datasets[0].data).toEqual([5, 1]);
  });

  it('Given_RatingDistribution_When_Building_Then_HasOneBarPerStar', () => {
    const config = ratingDistributionChart(tutorAnalytics().ratingDistribution, palette);

    expect(config.data.labels).toEqual(['1★', '2★', '3★', '4★', '5★']);
    expect(config.data.datasets[0].data).toEqual([0, 1, 0, 0, 1]);
  });

  it('Given_Partners_When_BuildingHorizontalBar_Then_UsesYIndexAxis', () => {
    const config = horizontalBarChart(['A', 'B'], [4, 2], 'Sessions', palette);

    expect(config.options?.indexAxis).toBe('y');
    expect(config.data.datasets[0].data).toEqual([4, 2]);
  });

  it('Given_BucketLabels_When_Formatting_Then_UsesWeekOrMonthFormat', () => {
    expect(formatBucketLabel('2026-06-15', 'Week')).toBe('15 Jun');
    expect(formatBucketLabel('2026-06', 'Month')).toBe('Jun 26');
    expect(formatBucketLabel('oops', 'Month')).toBe('oops');
  });

  it('Given_NoRootElement_When_ReadingPalette_Then_ReturnsFallbackColors', () => {
    expect(readChartPalette(null).accent).toBe('#6366f1');
  });

  it('Given_CssVariables_When_ReadingPalette_Then_UsesDesignSystemValues', () => {
    const root = document.createElement('div');
    root.style.setProperty('--accent-500', '#123456');
    document.body.appendChild(root);

    expect(readChartPalette(root).accent).toBe('#123456');

    root.remove();
  });
});
