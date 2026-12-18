import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';
import {
  AnalyticsPeriod,
  DEFAULT_ANALYTICS_PERIOD,
  TutorAnalyticsResponse,
} from '../../../../core/models/analytics.models';
import { AnalyticsService } from '../../../../core/services/analytics.service';
import { UserContextService } from '../../../../core/services/user-context.service';
import { ChartCardComponent } from '../chart-card/chart-card.component';
import { PeriodSelectorComponent } from '../period-selector/period-selector.component';
import { readChartPalette } from '../../chart-theme';
import {
  ratingDistributionChart,
  sessionTypeDoughnut,
  statusDoughnut,
  tutorSessionsAndEarningsChart,
} from '../../analytics-charts';

@Component({
  selector: 'app-tutor-analytics',
  standalone: true,
  imports: [ChartCardComponent, PeriodSelectorComponent, RouterLink, DecimalPipe, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tutor-analytics.component.html',
})
export class TutorAnalyticsComponent {
  private readonly analyticsService = inject(AnalyticsService);
  private readonly userContext = inject(UserContextService);
  private readonly palette = readChartPalette();
  private readonly reloadToken = signal(0);

  readonly period = signal<AnalyticsPeriod>(DEFAULT_ANALYTICS_PERIOD);
  readonly data = signal<TutorAnalyticsResponse | null>(null);
  readonly isLoading = signal(true);
  readonly errorMessage = signal<string | null>(null);
  readonly skeletonKpis = [1, 2, 3, 4, 5];

  readonly isEmpty = computed(() => this.data()?.kpis.totalSessions === 0);
  readonly hasDonations = computed(() => (this.data()?.kpis.totalDonationsReceived ?? 0) > 0);

  readonly availabilityLink = computed(() => {
    const tutorId = this.userContext.tutorId();
    return tutorId ? ['/tutors', tutorId, 'availability'] : ['/availability'];
  });

  readonly earningsChart = computed(() => {
    const d = this.data();
    return d ? tutorSessionsAndEarningsChart(d.sessionsAndEarningsOverTime, d.granularity, this.palette) : null;
  });

  readonly typeChart = computed(() => {
    const d = this.data();
    return d ? sessionTypeDoughnut(d.bySessionType, this.palette) : null;
  });

  readonly statusChart = computed(() => {
    const d = this.data();
    return d ? statusDoughnut(d.byStatus, this.palette) : null;
  });

  readonly ratingsChart = computed(() => {
    const d = this.data();
    return d ? ratingDistributionChart(d.ratingDistribution, this.palette) : null;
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
          this.analyticsService.getTutorAnalytics(period).pipe(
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
