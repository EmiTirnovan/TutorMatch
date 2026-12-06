import { TestBed } from '@angular/core/testing';
import { UrlTree } from '@angular/router';
import { landingGuard } from '../../../src/app/core/guards/landing.guard';
import { AuthService } from '../../../src/app/core/services/auth.service';

describe('landingGuard', () => {
  let authServiceMock: { isAuthenticated: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    authServiceMock = {
      isAuthenticated: vi.fn(),
    };

    TestBed.configureTestingModule({
      providers: [{ provide: AuthService, useValue: authServiceMock }],
    });
  });

  it('Given_Visitor_When_GuardRuns_Then_ReturnsTrue', () => {
    authServiceMock.isAuthenticated.mockReturnValue(false);

    const result = TestBed.runInInjectionContext(() =>
      landingGuard({} as any, { url: '/' } as any),
    );

    expect(result).toBe(true);
  });

  it('Given_AuthenticatedUser_When_GuardRuns_Then_ReturnsUrlTreeToTutorSearch', () => {
    authServiceMock.isAuthenticated.mockReturnValue(true);

    const result = TestBed.runInInjectionContext(() =>
      landingGuard({} as any, { url: '/' } as any),
    );

    expect(result).toBeInstanceOf(UrlTree);
    expect((result as UrlTree).toString()).toBe('/tutors/search');
  });
});
