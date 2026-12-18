import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { TutorAnalyticsComponent } from '../../../src/app/features/analytics/components/tutor-analytics/tutor-analytics.component';
import { AnalyticsService } from '../../../src/app/core/services/analytics.service';
import { UserContextService } from '../../../src/app/core/services/user-context.service';
import { TutorAnalyticsResponse } from '../../../src/app/core/models/analytics.models';
import { emptyTutorAnalytics, tutorAnalytics } from './analytics-fixtures';

describe('TutorAnalyticsComponent', () => {
  let fixture: ComponentFixture<TutorAnalyticsComponent>;
  let analyticsService: { getStudentAnalytics: ReturnType<typeof vi.fn>; getTutorAnalytics: ReturnType<typeof vi.fn> };

  const el = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const byTestId = (id: string): HTMLElement | null => el().querySelector(`[data-testid="${id}"]`);

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(TutorAnalyticsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(() => {
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);

    analyticsService = {
      getStudentAnalytics: vi.fn(),
      getTutorAnalytics: vi.fn().mockReturnValue(of(tutorAnalytics())),
    };

    TestBed.configureTestingModule({
      imports: [TutorAnalyticsComponent],
      providers: [
        provideRouter([]),
        { provide: AnalyticsService, useValue: analyticsService },
        { provide: UserContextService, useValue: { tutorId: () => 'tutor-alpha' } },
      ],
    });
  });

  afterEach(() => vi.restoreAllMocks());

  it('Given_ApiData_When_Rendering_Then_ShowsTutorKpis', async () => {
    await render();

    expect(analyticsService.getTutorAnalytics).toHaveBeenCalledWith('30d');
    expect(byTestId('kpi-completed')?.textContent).toContain('3');
    expect(byTestId('kpi-completed')?.textContent).toContain('1 upcoming');
    expect(byTestId('kpi-hours')?.textContent).toContain('2 unique students');
    expect(byTestId('kpi-earnings')?.textContent).toContain('400');
    expect(byTestId('kpi-completion')?.textContent).toContain('75%');
    expect(byTestId('kpi-rating')?.textContent).toContain('3.5');
    expect(byTestId('kpi-rating')?.textContent).toContain('2 reviews');
  });

  it('Given_NoDonations_When_Rendering_Then_HidesDonationBadge', async () => {
    await render();

    expect(byTestId('kpi-donations')).toBeNull();
  });

  it('Given_Donations_When_Rendering_Then_ShowsDonationBadge', async () => {
    const data = tutorAnalytics();
    analyticsService.getTutorAnalytics.mockReturnValue(
      of({ ...data, kpis: { ...data.kpis, totalDonationsReceived: 150 } }),
    );

    await render();

    expect(byTestId('kpi-donations')?.textContent).toContain('150 RON donations');
  });

  it('Given_ApiData_When_Rendering_Then_ShowsAllChartsAndTopStudents', async () => {
    await render();

    for (const id of ['chart-earnings-over-time', 'chart-type', 'chart-status', 'chart-ratings']) {
      expect(byTestId(id)).not.toBeNull();
    }

    const rows = el().querySelectorAll('[data-testid="top-student-row"]');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Ana Student');
    expect(rows[0].textContent).toContain('(2 done)');
  });

  it('Given_PeriodChange_When_SelectingTwelveMonths_Then_RefetchesWithNewPeriod', async () => {
    await render();
    analyticsService.getTutorAnalytics.mockReturnValue(of(tutorAnalytics({ period: '12m', granularity: 'Month' })));

    byTestId('period-12m')?.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(analyticsService.getTutorAnalytics).toHaveBeenLastCalledWith('12m');
    expect(byTestId('chart-earnings-over-time')?.textContent).toContain('Monthly');
  });

  it('Given_NoSessions_When_Rendering_Then_ShowsEmptyStateWithAvailabilityCta', async () => {
    analyticsService.getTutorAnalytics.mockReturnValue(of(emptyTutorAnalytics('all')));

    await render();

    expect(byTestId('analytics-empty')?.textContent).toContain('No sessions taught yet');
    expect(byTestId('analytics-empty-cta')?.getAttribute('href')).toBe('/tutors/tutor-alpha/availability');
    expect(byTestId('kpi-grid')).toBeNull();
  });

  it('Given_PendingRequest_When_Loading_Then_ShowsSkeleton', async () => {
    analyticsService.getTutorAnalytics.mockReturnValue(new Subject());

    await render();

    expect(byTestId('analytics-skeleton')).not.toBeNull();
  });

  it('Given_ApiError_When_Loading_Then_ShowsErrorAlert', async () => {
    analyticsService.getTutorAnalytics.mockReturnValue(throwError(() => new Error('boom')));

    await render();

    expect(byTestId('analytics-error')?.textContent).toContain('could not load');
  });

  it('Given_Destroy_When_RequestIsPending_Then_Unsubscribes', async () => {
    const pending = new Subject<TutorAnalyticsResponse>();
    analyticsService.getTutorAnalytics.mockReturnValue(pending);
    await render();

    fixture.destroy();

    expect(pending.observed).toBe(false);
  });
});
