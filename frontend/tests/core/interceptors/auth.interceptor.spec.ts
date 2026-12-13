import { TestBed } from '@angular/core/testing';
import { HttpClient, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { authInterceptor } from '../../../src/app/core/interceptors/auth.interceptor';
import { AuthService } from '../../../src/app/core/services/auth.service';
import { AuthResponse } from '../../../src/app/core/models/auth.models';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let authService: AuthService;
  let router: { navigate: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    localStorage.clear();
    router = { navigate: vi.fn() };

    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        AuthService,
        { provide: Router, useValue: router }
      ]
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    authService = TestBed.inject(AuthService);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('Given_TokenAvailable_When_MakingApiRequest_Then_AppendsAuthorizationBearerHeader', () => {
    authService.token.set('jwt-test-token-123');

    http.get('/api/v2/sessions').subscribe();

    const req = httpMock.expectOne('/api/v2/sessions');
    expect(req.request.headers.get('Authorization')).toBe('Bearer jwt-test-token-123');
    req.flush([]);
  });

  it('Given_NoToken_When_MakingApiRequest_Then_DoesNotAddAuthorizationHeader', () => {
    authService.token.set(null);

    http.get('/api/v2/sessions').subscribe();

    const req = httpMock.expectOne('/api/v2/sessions');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush([]);
  });

  it('Given_TokenAvailable_When_RequestIsExternal_Then_DoesNotAddAuthorizationHeader', () => {
    authService.token.set('jwt-test-token-123');

    http.get('https://nominatim.openstreetmap.org/search?format=json').subscribe();

    const req = httpMock.expectOne('https://nominatim.openstreetmap.org/search?format=json');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush([]);
  });

  it('Given_TokenAvailable_When_RequestIsProtocolRelativeExternal_Then_DoesNotLeakToken', () => {
    authService.token.set('jwt-test-token-123');

    http.get('//evil.example.com/steal').subscribe();

    const req = httpMock.expectOne('//evil.example.com/steal');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush([]);
  });

  it('Given_ExpiredAccessTokenAndValidRefreshToken_When_ApiReturns401_Then_RefreshesAndRetriesTransparently', () => {
    authService.handleAuthSuccess({
      token: 'expired-jwt',
      refreshToken: 'valid-refresh-1',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    });

    let result: unknown;
    http.get('/api/v2/sessions').subscribe((res) => (result = res));

    const firstAttempt = httpMock.expectOne('/api/v2/sessions');
    expect(firstAttempt.request.headers.get('Authorization')).toBe('Bearer expired-jwt');
    firstAttempt.flush({ message: 'Expired' }, { status: 401, statusText: 'Unauthorized' });

    const refreshReq = httpMock.expectOne('/api/auth/refresh');
    expect(refreshReq.request.method).toBe('POST');
    expect(refreshReq.request.body).toEqual({ refreshToken: 'valid-refresh-1' });
    expect(refreshReq.request.headers.has('Authorization')).toBe(false);

    const rotatedResponse: AuthResponse = {
      token: 'fresh-jwt',
      refreshToken: 'valid-refresh-2',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    };
    refreshReq.flush(rotatedResponse);

    const retryAttempt = httpMock.expectOne('/api/v2/sessions');
    expect(retryAttempt.request.headers.get('Authorization')).toBe('Bearer fresh-jwt');
    retryAttempt.flush([{ id: 'session-1' }]);

    expect(result).toEqual([{ id: 'session-1' }]);
    expect(authService.getToken()).toBe('fresh-jwt');
    expect(authService.getRefreshToken()).toBe('valid-refresh-2');
  });

  it('Given_ConcurrentRequestsReturning401_When_Refreshing_Then_RefreshesOnceAndRetriesAllRequests', () => {
    authService.handleAuthSuccess({
      token: 'expired-jwt',
      refreshToken: 'shared-refresh-1',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    });

    let sessionsResult: unknown;
    let profileResult: unknown;
    http.get('/api/v2/sessions').subscribe((res) => (sessionsResult = res));
    http.get('/api/auth/me').subscribe((res) => (profileResult = res));

    const req1 = httpMock.expectOne('/api/v2/sessions');
    const req2 = httpMock.expectOne('/api/auth/me');
    req1.flush({}, { status: 401, statusText: 'Unauthorized' });
    req2.flush({}, { status: 401, statusText: 'Unauthorized' });

    const refreshReq = httpMock.expectOne('/api/auth/refresh');
    refreshReq.flush({
      token: 'rotated-jwt',
      refreshToken: 'shared-refresh-2',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    } satisfies AuthResponse);

    const retry1 = httpMock.expectOne('/api/v2/sessions');
    const retry2 = httpMock.expectOne('/api/auth/me');
    expect(retry1.request.headers.get('Authorization')).toBe('Bearer rotated-jwt');
    expect(retry2.request.headers.get('Authorization')).toBe('Bearer rotated-jwt');

    retry1.flush(['s1']);
    retry2.flush({ email: 'student@tutormatch.ro' });

    expect(sessionsResult).toEqual(['s1']);
    expect(profileResult).toEqual({ email: 'student@tutormatch.ro' });
  });

  it('Given_RefreshFails_When_ApiReturns401_Then_ClearsSessionAndNavigatesToLogin', () => {
    authService.handleAuthSuccess({
      token: 'expired-jwt',
      refreshToken: 'revoked-refresh',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    });

    let capturedError: HttpErrorResponse | undefined;
    http.get('/api/v2/sessions').subscribe({
      error: (err) => (capturedError = err)
    });

    httpMock.expectOne('/api/v2/sessions').flush({}, { status: 401, statusText: 'Unauthorized' });
    httpMock.expectOne('/api/auth/refresh').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(capturedError?.status).toBe(401);
    expect(authService.isAuthenticated()).toBe(false);
    expect(authService.getToken()).toBeNull();
    expect(authService.getRefreshToken()).toBeNull();
    expect(router.navigate).toHaveBeenCalledWith(['/login']);
  });

  it('Given_401OnRefreshOrLoginEndpoint_When_Intercepted_Then_DoesNotTriggerRefreshLoop', () => {
    authService.handleAuthSuccess({
      token: 'some-jwt',
      refreshToken: 'some-refresh',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    });

    let loginStatus = 0;
    http.post('/api/auth/login', { email: 'a@b.ro', password: 'wrong' }).subscribe({
      error: (err: HttpErrorResponse) => (loginStatus = err.status)
    });

    const loginReq = httpMock.expectOne('/api/auth/login');
    expect(loginReq.request.headers.has('Authorization')).toBe(false);
    loginReq.flush({}, { status: 401, statusText: 'Unauthorized' });

    httpMock.expectNone('/api/auth/refresh');
    expect(loginStatus).toBe(401);
  });

  it('Given_401WithoutRefreshToken_When_ApiRequestFails_Then_PropagatesErrorWithoutCallingRefresh', () => {
    authService.token.set('jwt-without-refresh');

    let capturedStatus = 0;
    http.get('/api/v2/sessions').subscribe({
      error: (err: HttpErrorResponse) => (capturedStatus = err.status)
    });

    httpMock.expectOne('/api/v2/sessions').flush({}, { status: 401, statusText: 'Unauthorized' });

    httpMock.expectNone('/api/auth/refresh');
    expect(capturedStatus).toBe(401);
  });

  it('Given_SuccessfulRefresh_When_RetriedRequestReturns403_Then_Propagates403WithoutClearingSession', () => {
    authService.handleAuthSuccess({
      token: 'expired-jwt',
      refreshToken: 'valid-refresh-1',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    });

    let capturedStatus = 0;
    http.get('/api/v2/tutors/other/profile').subscribe({
      error: (err: HttpErrorResponse) => (capturedStatus = err.status)
    });

    httpMock.expectOne('/api/v2/tutors/other/profile').flush({}, { status: 401, statusText: 'Unauthorized' });
    httpMock.expectOne('/api/auth/refresh').flush({
      token: 'fresh-jwt',
      refreshToken: 'valid-refresh-2',
      userId: 'u-1',
      email: 'student@tutormatch.ro',
      fullName: 'Student One',
      role: 'Student'
    } satisfies AuthResponse);
    httpMock.expectOne('/api/v2/tutors/other/profile').flush({}, { status: 403, statusText: 'Forbidden' });

    expect(capturedStatus).toBe(403);
    expect(authService.isAuthenticated()).toBe(true);
    expect(authService.getToken()).toBe('fresh-jwt');
    expect(router.navigate).not.toHaveBeenCalled();
  });
});
