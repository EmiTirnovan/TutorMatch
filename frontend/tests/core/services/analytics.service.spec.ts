import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AnalyticsService } from '../../../src/app/core/services/analytics.service';

describe('AnalyticsService', () => {
  let service: AnalyticsService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [AnalyticsService, provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AnalyticsService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('Given_Period_When_GettingStudentAnalytics_Then_CallsStudentEndpointWithPeriod', () => {
    let received: unknown;
    service.getStudentAnalytics('90d').subscribe((response) => (received = response));

    const req = httpTesting.expectOne((r) => r.url === '/api/analytics/student');
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('period')).toBe('90d');
    req.flush({ period: '90d' });

    expect(received).toEqual({ period: '90d' });
  });

  it('Given_Period_When_GettingTutorAnalytics_Then_CallsTutorEndpointWithPeriod', () => {
    service.getTutorAnalytics('all').subscribe();

    const req = httpTesting.expectOne((r) => r.url === '/api/analytics/tutor');
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('period')).toBe('all');
    req.flush({});
  });
});
