import { ChartConfiguration } from 'chart.js';
import {
  AnalyticsGranularity,
  RatingDistribution,
  STATUS_LABELS,
  SessionTypeCount,
  StatusCount,
  StudentSessionsOverTime,
  TutorSessionsAndEarnings,
} from '../../core/models/analytics.models';
import { ChartPalette, formatBucketLabel, statusColors } from './chart-theme';

/**
 * Pure builders that turn API payloads into Chart.js configurations. Kept free of Angular
 * so they are trivial to unit test and reuse between the student and tutor dashboards.
 */

function baseScales(palette: ChartPalette) {
  return {
    x: { grid: { display: false }, ticks: { color: palette.text } },
    y: {
      beginAtZero: true,
      grid: { color: palette.grid },
      ticks: { color: palette.text, precision: 0 },
    },
  };
}

function legend(palette: ChartPalette) {
  return { position: 'bottom' as const, labels: { color: palette.text, usePointStyle: true, boxWidth: 8 } };
}

export function studentSessionsChart(
  points: StudentSessionsOverTime[],
  granularity: AnalyticsGranularity,
  palette: ChartPalette,
): ChartConfiguration {
  return {
    type: 'bar',
    data: {
      labels: points.map((p) => formatBucketLabel(p.label, granularity)),
      datasets: [
        {
          type: 'bar',
          label: 'Sessions',
          data: points.map((p) => p.sessionsCount),
          backgroundColor: palette.accentSoft,
          borderColor: palette.accent,
          borderWidth: 1,
          borderRadius: 6,
          yAxisID: 'y',
        },
        {
          type: 'line',
          label: 'Hours learned',
          data: points.map((p) => p.hours),
          borderColor: palette.success,
          backgroundColor: palette.success,
          tension: 0.35,
          pointRadius: 3,
          yAxisID: 'y1',
        },
      ],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'index', intersect: false },
      plugins: { legend: legend(palette) },
      scales: {
        ...baseScales(palette),
        y1: {
          beginAtZero: true,
          position: 'right',
          grid: { drawOnChartArea: false },
          ticks: { color: palette.text },
        },
      },
    },
  } as ChartConfiguration;
}

export function tutorSessionsAndEarningsChart(
  points: TutorSessionsAndEarnings[],
  granularity: AnalyticsGranularity,
  palette: ChartPalette,
): ChartConfiguration {
  return {
    type: 'bar',
    data: {
      labels: points.map((p) => formatBucketLabel(p.label, granularity)),
      datasets: [
        {
          type: 'bar',
          label: 'Completed sessions',
          data: points.map((p) => p.completedSessions),
          backgroundColor: palette.accentSoft,
          borderColor: palette.accent,
          borderWidth: 1,
          borderRadius: 6,
          yAxisID: 'y',
        },
        {
          type: 'line',
          label: 'Estimated earnings (RON)',
          data: points.map((p) => p.estimatedEarnings),
          borderColor: palette.success,
          backgroundColor: palette.success,
          tension: 0.35,
          pointRadius: 3,
          yAxisID: 'y1',
        },
      ],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'index', intersect: false },
      plugins: { legend: legend(palette) },
      scales: {
        ...baseScales(palette),
        y1: {
          beginAtZero: true,
          position: 'right',
          grid: { drawOnChartArea: false },
          ticks: { color: palette.text },
        },
      },
    },
  } as ChartConfiguration;
}

function doughnut(labels: string[], values: number[], colors: string[], palette: ChartPalette): ChartConfiguration {
  return {
    type: 'doughnut',
    data: {
      labels,
      datasets: [{ data: values, backgroundColor: colors, borderWidth: 2, borderColor: '#ffffff' }],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      cutout: '65%',
      plugins: { legend: legend(palette) },
    },
  } as ChartConfiguration;
}

export function statusDoughnut(byStatus: StatusCount[], palette: ChartPalette): ChartConfiguration {
  const colors = statusColors(palette);
  return doughnut(
    byStatus.map((s) => STATUS_LABELS[s.status] ?? s.status),
    byStatus.map((s) => s.count),
    byStatus.map((s) => colors[s.status] ?? palette.muted),
    palette,
  );
}

export function sessionTypeDoughnut(byType: SessionTypeCount[], palette: ChartPalette): ChartConfiguration {
  return doughnut(
    byType.map((t) => (t.type === 'Physical' ? 'In person' : 'Online')),
    byType.map((t) => t.count),
    byType.map((t) => (t.type === 'Physical' ? palette.warning : palette.accent)),
    palette,
  );
}

export function ratingDistributionChart(distribution: RatingDistribution[], palette: ChartPalette): ChartConfiguration {
  return {
    type: 'bar',
    data: {
      labels: distribution.map((r) => `${r.stars}★`),
      datasets: [
        {
          label: 'Ratings',
          data: distribution.map((r) => r.count),
          backgroundColor: palette.warning,
          borderRadius: 6,
        },
      ],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false } },
      scales: baseScales(palette),
    },
  } as ChartConfiguration;
}

export function horizontalBarChart(
  labels: string[],
  values: number[],
  datasetLabel: string,
  palette: ChartPalette,
): ChartConfiguration {
  return {
    type: 'bar',
    data: {
      labels,
      datasets: [{ label: datasetLabel, data: values, backgroundColor: palette.accent, borderRadius: 6 }],
    },
    options: {
      indexAxis: 'y',
      responsive: true,
      maintainAspectRatio: false,
      plugins: { legend: { display: false } },
      scales: {
        x: { beginAtZero: true, grid: { color: palette.grid }, ticks: { color: palette.text, precision: 0 } },
        y: { grid: { display: false }, ticks: { color: palette.text } },
      },
    },
  } as ChartConfiguration;
}
