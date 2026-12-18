import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { routes } from '../src/app/app.routes';
import { AuthService } from '../src/app/core/services/auth.service';
import { SearchTutorsComponent } from '../src/app/features/tutors/components/search-tutors/search-tutors.component';
import { TutorProfileComponent } from '../src/app/features/tutors/components/tutor-profile/tutor-profile.component';
import { MySessionsComponent } from '../src/app/features/sessions/components/my-sessions/my-sessions.component';
import { EditProfileComponent } from '../src/app/features/tutors/components/edit-profile/edit-profile.component';
import { LandingComponent } from '../src/app/features/landing/components/landing/landing.component';
import { landingGuard } from '../src/app/core/guards/landing.guard';
import { authGuard } from '../src/app/core/guards/auth.guard';
import { AnalyticsPageComponent } from '../src/app/features/analytics/components/analytics-page/analytics-page.component';

describe('app routes', () => {
  const indexOfPath = (path: string): number => routes.findIndex((route) => route.path === path);

  let authenticated = true;

  beforeEach(() => {
    authenticated = true;
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => authenticated,
            currentUser: () => ({ id: '123e4567-e89b-12d3-a456-426614174000', email: 'tutor@test.com', fullName: 'Test Tutor', role: 'tutor' })
          }
        }
      ]
    });
  });

  it('Given_ProfilePath_When_ReadingRoutes_Then_MapsToEditProfileComponent', () => {
    const route = routes.find((candidate) => candidate.path === 'profile');

    expect(route?.component).toBe(EditProfileComponent);
  });

  it('Given_SearchPath_When_ReadingRoutes_Then_MapsToSearchTutorsComponent', () => {
    const route = routes.find((candidate) => candidate.path === 'tutors/search');

    expect(route?.component).toBe(SearchTutorsComponent);
  });

  it('Given_SearchPath_When_ComparingWithProfileRoute_Then_IsDeclaredBeforeIdParameter', () => {
    expect(indexOfPath('tutors/search')).toBeGreaterThan(-1);
    expect(indexOfPath('tutors/search')).toBeLessThan(indexOfPath('tutors/:id'));
  });

  it('Given_SearchUrl_When_Navigating_Then_ActivatesSearchPageInsteadOfTutorProfile', async () => {
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/tutors/search', SearchTutorsComponent);

    expect(component).toBeInstanceOf(SearchTutorsComponent);
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain('Discover tutors');
  });

  it('Given_TutorIdUrl_When_Navigating_Then_ActivatesTutorProfile', async () => {
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/tutors/123e4567-e89b-12d3-a456-426614174000', TutorProfileComponent);

    expect(component).toBeInstanceOf(TutorProfileComponent);
  });

  it('Given_SessionsUrl_When_Navigating_Then_ActivatesMySessionsComponent', async () => {
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/sessions', MySessionsComponent);

    expect(component).toBeInstanceOf(MySessionsComponent);
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain('My Sessions');
  });

  it('Given_AnalyticsPath_When_ReadingRoutes_Then_IsLazyLoadedBehindAuthGuard', async () => {
    const route = routes.find((candidate) => candidate.path === 'analytics');

    expect(route?.canActivate).toEqual([authGuard]);
    expect(await route?.loadComponent?.()).toBe(AnalyticsPageComponent);
  });

  it('Given_RootPath_When_ReadingRoutes_Then_MapsToLandingComponentBehindLandingGuard', () => {
    const route = routes.find((candidate) => candidate.path === '');

    expect(route?.component).toBe(LandingComponent);
    expect(route?.canActivate).toEqual([landingGuard]);
    expect(route?.pathMatch).toBe('full');
  });

  it('Given_Visitor_When_NavigatingToRoot_Then_ActivatesLandingPage', async () => {
    authenticated = false;
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/', LandingComponent);

    expect(component).toBeInstanceOf(LandingComponent);
    expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toContain('Find a tutor');
  });

  it('Given_AuthenticatedUser_When_NavigatingToRoot_Then_RedirectsToTutorSearch', async () => {
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/', SearchTutorsComponent);

    expect(component).toBeInstanceOf(SearchTutorsComponent);
    expect(TestBed.inject(Router).url).toBe('/tutors/search');
  });

  it('Given_UnknownUrl_When_NavigatingAsVisitor_Then_RedirectsToLandingPage', async () => {
    authenticated = false;
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/does/not/exist', LandingComponent);

    expect(component).toBeInstanceOf(LandingComponent);
  });

  it('Given_UnknownUrl_When_NavigatingAsAuthenticatedUser_Then_EndsOnTutorSearch', async () => {
    const harness = await RouterTestingHarness.create();

    const component = await harness.navigateByUrl('/does/not/exist', SearchTutorsComponent);

    expect(component).toBeInstanceOf(SearchTutorsComponent);
  });
});
