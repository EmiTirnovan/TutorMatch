import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { Subject, of, throwError } from 'rxjs';
import { RegisterComponent } from '../../../src/app/features/auth/components/register/register.component';
import { AuthService } from '../../../src/app/core/services/auth.service';

describe('RegisterComponent', () => {
  let fixture: ComponentFixture<RegisterComponent>;
  let component: RegisterComponent;
  let authService: {
    register: ReturnType<typeof vi.fn>;
    loginWithGoogle: ReturnType<typeof vi.fn>;
    renderGoogleButton: ReturnType<typeof vi.fn>;
  };
  let router: Router;

  beforeEach(async () => {
    authService = {
      register: vi.fn(),
      loginWithGoogle: vi.fn(),
      renderGoogleButton: vi.fn()
    };

    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: authService }
      ]
    }).compileComponents();

    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigateByUrl').mockReturnValue(Promise.resolve(true));

    fixture = TestBed.createComponent(RegisterComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('Given_InitialState_When_Rendered_Then_RoleDefaultsToStudent', () => {
    expect(component.registerForm.get('role')?.value).toBe('Student');
    expect(component.registerForm.valid).toBe(false);
  });

  it('Given_RoleButton_When_SetRoleCalled_Then_UpdatesFormRole', () => {
    component.setRole('Tutor');
    expect(component.registerForm.get('role')?.value).toBe('Tutor');

    component.setRole('Student');
    expect(component.registerForm.get('role')?.value).toBe('Student');
  });

  it('Given_ValidForm_When_Submit_Then_CallsRegisterAndNavigatesToSessions', () => {
    component.registerForm.setValue({
      fullName: 'Andrei Popa',
      email: 'andrei@tutormatch.ro',
      password: 'password123',
      confirmPassword: 'password123',
      role: 'Tutor'
    });
    authService.register.mockReturnValue(
      of({
        token: 'token-123',
        userId: 'u-tutor',
        email: 'andrei@tutormatch.ro',
        fullName: 'Andrei Popa',
        role: 'Tutor'
      })
    );

    component.onSubmit();

    expect(authService.register).toHaveBeenCalledWith({
      fullName: 'Andrei Popa',
      email: 'andrei@tutormatch.ro',
      password: 'password123',
      role: 'Tutor'
    });
    expect(router.navigateByUrl).toHaveBeenCalledWith('/sessions');
  });

  it('Given_MismatchedPasswords_When_Validating_Then_FormIsInvalid', () => {
    component.registerForm.setValue({
      fullName: 'Andrei Popa',
      email: 'andrei@tutormatch.ro',
      password: 'password123',
      confirmPassword: 'differentpassword',
      role: 'Student'
    });

    expect(component.registerForm.invalid).toBe(true);
    expect(component.registerForm.hasError('passwordMismatch')).toBe(true);

    component.onSubmit();
    expect(authService.register).not.toHaveBeenCalled();
  });

  it('Given_RegistrationError_When_Submit_Then_DisplaysErrorMessage', () => {
    component.registerForm.setValue({
      fullName: 'Andrei Popa',
      email: 'existing@tutormatch.ro',
      password: 'password123',
      confirmPassword: 'password123',
      role: 'Student'
    });
    authService.register.mockReturnValue(
      throwError(() => ({
        error: { description: 'A user with this email already exists.' }
      }))
    );

    component.onSubmit();

    expect(component.errorMessage()).toBe('A user with this email already exists.');
    expect(router.navigateByUrl).not.toHaveBeenCalled();
  });

  it('Given_GoogleRegister_When_OnGoogleRegisterCalled_Then_PassesRoleAndNavigates', () => {
    component.setRole('Tutor');
    authService.loginWithGoogle.mockReturnValue(
      of({
        token: 'token-google',
        userId: 'u-google',
        email: 'andrei.google@tutormatch.ro',
        fullName: 'Andrei Google',
        role: 'Tutor'
      })
    );

    component.onGoogleRegister('mock-google-token');

    expect(authService.loginWithGoogle).toHaveBeenCalledWith({
      credential: 'mock-google-token',
      role: 'Tutor'
    });
    expect(router.navigateByUrl).toHaveBeenCalledWith('/sessions');
  });

  describe('teardown', () => {
    it('Given_PendingRegisterRequest_When_ComponentDestroyed_Then_CancelsTheRequest', () => {
      const pending = new Subject<never>();
      authService.register.mockReturnValue(pending);
      component.registerForm.setValue({
        fullName: 'Andrei Popa',
        email: 'andrei@tutormatch.ro',
        password: 'password123',
        confirmPassword: 'password123',
        role: 'Student'
      });

      component.onSubmit();
      expect(pending.observed).toBe(true);
      fixture.destroy();

      expect(pending.observed).toBe(false);
    });

    it('Given_PendingGoogleRegisterRequest_When_ComponentDestroyed_Then_CancelsTheRequest', () => {
      const pending = new Subject<never>();
      authService.loginWithGoogle.mockReturnValue(pending);

      component.onGoogleRegister('google-credential');
      expect(pending.observed).toBe(true);
      fixture.destroy();

      expect(pending.observed).toBe(false);
    });
  });
});

describe('RegisterComponent initial role from query param', () => {
  const create = async (queryParams: Record<string, string>): Promise<ComponentFixture<RegisterComponent>> => {
    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(queryParams) } } },
        { provide: AuthService, useValue: { register: vi.fn(), loginWithGoogle: vi.fn(), renderGoogleButton: vi.fn() } }
      ]
    }).compileComponents();
    const fixture = TestBed.createComponent(RegisterComponent);
    fixture.detectChanges();
    return fixture;
  };

  const roleOf = (fixture: ComponentFixture<RegisterComponent>): string | null | undefined =>
    fixture.componentInstance.registerForm.get('role')?.value;

  const activeCard = (fixture: ComponentFixture<RegisterComponent>): string | null | undefined =>
    (fixture.nativeElement as HTMLElement).querySelector('.role-card.active')?.getAttribute('data-testid');

  it('Given_RoleTutorQueryParam_When_Rendered_Then_TutorIsPreselected', async () => {
    const fixture = await create({ role: 'tutor' });

    expect(roleOf(fixture)).toBe('Tutor');
    expect(activeCard(fixture)).toBe('role-tutor-btn');
  });

  it('Given_UppercaseTutorWithSpaces_When_Rendered_Then_TutorIsPreselected', async () => {
    const fixture = await create({ role: ' TUTOR ' });

    expect(roleOf(fixture)).toBe('Tutor');
  });

  it('Given_NoQueryParam_When_Rendered_Then_StudentIsPreselected', async () => {
    const fixture = await create({});

    expect(roleOf(fixture)).toBe('Student');
    expect(activeCard(fixture)).toBe('role-student-btn');
  });

  it('Given_RoleStudentQueryParam_When_Rendered_Then_StudentIsPreselected', async () => {
    const fixture = await create({ role: 'student' });

    expect(roleOf(fixture)).toBe('Student');
  });

  it('Given_UnknownRoleQueryParam_When_Rendered_Then_FallsBackToStudent', async () => {
    const fixture = await create({ role: 'admin' });

    expect(roleOf(fixture)).toBe('Student');
  });

  it('Given_PreselectedTutor_When_UserPicksStudent_Then_UserChoiceWins', async () => {
    const fixture = await create({ role: 'tutor' });

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[data-testid="role-student-btn"]')!.click();
    fixture.detectChanges();

    expect(roleOf(fixture)).toBe('Student');
    expect(activeCard(fixture)).toBe('role-student-btn');
  });
});