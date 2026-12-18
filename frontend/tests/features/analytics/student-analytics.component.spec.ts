import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { StudentAnalyticsComponent } from '../../../src/app/features/analytics/components/student-analytics/student-analytics.component';
import { AnalyticsService } from '../../../src/app/core/services/analytics.service';
import { StudentAnalyticsResponse } from '../../../src/app/core/models/analytics.models';
import { emptyStudentAnalytics, studentAnalytics } from './analytics-fixtures';

describe('StudentAnalyticsComponent', () => {
  let fixture: ComponentFixture<StudentAnalyticsComponent>;
  let analyticsService: { getStudentAnalytics: ReturnType<typeof vi.fn>; getTutorAnalytics: ReturnType<typeof vi.fn> };

  const el = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const byTestId = (id: string): HTMLElement | null => el().querySelector(`[data-testid="${id}"]`);

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(StudentAnalyticsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  beforeEach(() => {
    // jsdom has no canvas implementation; the chart wrapper skips drawing when no context is available.
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);

    analyticsService = {
      getStudentAnalytics: vi.fn().mockReturnValue(of(studentAnalytics())),
      getTutorAnalytics: vi.fn(),
    };

    TestBed.configureTestingModule({
      imports: [StudentAnalyticsComponent],
      providers: [provideRouter([]), { provide: AnalyticsService, useValue: analyticsService }],
    });
  });

  afterEach(() => vi.restoreAllMocks());

  it('Given_ApiData_When_Rendering_Then_ShowsKpisFromResponse', async () => {
    await render();

    expect(analyticsService.getStudentAnalytics).toHaveBeenCalledWith('30d');
    expect(byTestId('kpi-completed')?.textContent).toContain('3');
    expect(byTestId('kpi-completed')?.textContent).toContain('of 6 booked');
    expect(byTestId('kpi-hours')?.textContent).toContain('4.5');
    expect(byTestId('kpi-hours')?.textContent).toContain('375 RON');
    expect(byTestId('kpi-upcoming')?.textContent).toContain('2 cancelled');
    expect(byTestId('kpi-tutors')?.textContent).toContain('4.0★');
  });

  it('Given_ApiData_When_Rendering_Then_ShowsChartsSubjectsAndTopTutors', async () => {
    await render();

    expect(byTestId('chart-sessions-over-time')).not.toBeNull();
    expect(byTestId('chart-status')).not.toBeNull();
    expect(byTestId('chart-type')).not.toBeNull();
    expect(byTestId('top-subjects')?.textContent).toContain('Math · 2');

    const rows = el().querySelectorAll('[data-testid="top-tutor-row"]');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Alpha Tutor');
    expect(rows[0].textContent).toContain('5.0★');
    expect(rows[1].textContent).toContain('upcoming');
    const links = Array.from(rows[0].querySelectorAll('a')).map((a) => a.getAttribute('href'));
    expect(links).toEqual(['/tutors/tutor-alpha', '/tutors/tutor-alpha']);
  });

  it('Given_PeriodChange_When_SelectingThreeMonths_Then_RequestsNewPeriod', async () => {
    await render();
    analyticsService.getStudentAnalytics.mockReturnValue(of(studentAnalytics({ period: '90d' })));

    byTestId('period-90d')?.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(analyticsService.getStudentAnalytics).toHaveBeenLastCalledWith('90d');
    expect(byTestId('period-90d')?.getAttribute('aria-pressed')).toBe('true');
  });

  it('Given_RapidPeriodChanges_When_RequestsOverlap_Then_OnlyLatestResponseIsShown', async () => {
    const slow = new Subject<StudentAnalyticsResponse>();
    await render();
    analyticsService.getStudentAnalytics
      .mockReturnValueOnce(slow)
      .mockReturnValueOnce(of(studentAnalytics({ period: 'all', granularity: 'Month' })));

    fixture.componentInstance.period.set('12m');
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.componentInstance.period.set('all');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(slow.observed).toBe(false);
    expect(fixture.componentInstance.data()?.period).toBe('all');
  });

  it('Given_PendingRequest_When_Loading_Then_ShowsSkeleton', async () => {
    analyticsService.getStudentAnalytics.mockReturnValue(new Subject());

    await render();

    expect(byTestId('analytics-skeleton')).not.toBeNull();
    expect(byTestId('kpi-grid')).toBeNull();
  });

  it('Given_NoSessions_When_Rendering_Then_ShowsEmptyStateWithSearchCta', async () => {
    analyticsService.getStudentAnalytics.mockReturnValue(of(emptyStudentAnalytics('all')));

    await render();

    expect(byTestId('analytics-empty')?.textContent).toContain('No sessions yet');
    expect(byTestId('analytics-empty-cta')?.getAttribute('href')).toBe('/tutors/search');
    expect(byTestId('kpi-grid')).toBeNull();
  });

  it('Given_NoSessionsInPeriod_When_Rendering_Then_SuggestsLongerPeriod', async () => {
    analyticsService.getStudentAnalytics.mockReturnValue(of(emptyStudentAnalytics('30d')));

    await render();

    expect(byTestId('analytics-empty')?.textContent).toContain('No sessions in this period');
  });

  it('Given_ApiError_When_Retrying_Then_ReloadsData', async () => {
    analyticsService.getStudentAnalytics.mockReturnValue(throwError(() => new Error('boom')));
    await render();

    expect(byTestId('analytics-error')).not.toBeNull();

    analyticsService.getStudentAnalytics.mockReturnValue(of(studentAnalytics()));
    (byTestId('analytics-error')?.querySelector('button') as HTMLButtonElement).click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(byTestId('analytics-error')).toBeNull();
    expect(byTestId('kpi-grid')).not.toBeNull();
    expect(analyticsService.getStudentAnalytics).toHaveBeenCalledTimes(2);
  });

  it('Given_Destroy_When_RequestIsPending_Then_Unsubscribes', async () => {
    const pending = new Subject<StudentAnalyticsResponse>();
    analyticsService.getStudentAnalytics.mockReturnValue(pending);
    await render();
    expect(pending.observed).toBe(true);

    fixture.destroy();

    expect(pending.observed).toBe(false);
  });
});
