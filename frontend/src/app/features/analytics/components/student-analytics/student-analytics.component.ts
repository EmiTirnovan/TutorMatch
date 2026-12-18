import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';
import {
  AnalyticsPeriod,
  DEFAULT_ANALYTICS_PERIOD,
  StudentAnalyticsResponse,
} from '../../../../core/models/analytics.models';
import { AnalyticsService } from '../../../../core/services/analytics.service';
import { ChartCardComponent } from '../chart-card/chart-card.component';
import { PeriodSelectorComponent } from '../period-selector/period-selector.component';
import { readChartPalette } from '../../chart-theme';
import {
  horizontalBarChart,
  sessionTypeDoughnut,
  statusDoughnut,
  studentSessionsChart,
} from '../../analytics-charts';

const TOP_TUTORS_IN_CHART = 8;

@Component({
  selector: 'app-student-analytics',
  standalone: true,
  imports: [ChartCardComponent, PeriodSelectorComponent, RouterLink, DecimalPipe, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './student-analytics.component.html',
})
export class StudentAnalyticsComponent {
  private readonly analyticsService = inject(AnalyticsService);
  private readonly palette = readChartPalette();
  private readonly reloadToken = signal(0);

  readonly period = signal<AnalyticsPeriod>(DEFAULT_ANALYTICS_PERIOD);
  readonly data = signal<StudentAnalyticsResponse | null>(null);
  readonly isLoading = signal(true);
  readonly errorMessage = signal<string | null>(null);
  readonly skeletonKpis = [1, 2, 3, 4];

  readonly isEmpty = computed(() => this.data()?.kpis.totalSessions === 0);

  readonly sessionsChart = computed(() => {
    const d = this.data();
    return d ? studentSessionsChart(d.sessionsOverTime, d.granularity, this.palette) : null;
  });

  readonly statusChart = computed(() => {
    const d = this.data();
    return d ? statusDoughnut(d.byStatus, this.palette) : null;
  });

  readonly typeChart = computed(() => {
    const d = this.data();
    return d ? sessionTypeDoughnut(d.bySessionType, this.palette) : null;
  });

  readonly topTutorsChart = computed(() => {
    const tutors = (this.data()?.topTutors ?? []).slice(0, TOP_TUTORS_IN_CHART);
    return horizontalBarChart(
      tutors.map((t) => t.tutorName),
      tutors.map((t) => t.sessionsCount),
      'Sessions',
      this.palette,
    );
  });

  constructor() {
    const request = computed(() => ({ period: this.period(), token: this.reloadToken() }));

    toObservable(request)
      .pipe(
        tap(() => {
          this.isLoading.set(true);
          this.errorMessage.set(null);
        }),
        switchMap(({ period }) =>
          this.analyticsService.getStudentAnalytics(period).pipe(
            catchError(() => {
              this.errorMessage.set('We could not load your statistics. Please try again.');
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((response) => {
        if (response) {
          this.data.set(response);
        }
        this.isLoading.set(false);
      });
  }

  reload(): void {
    this.reloadToken.update((value) => value + 1);
  }
}
