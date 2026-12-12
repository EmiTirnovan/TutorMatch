import {
  AfterViewInit,
  Component,
  ElementRef,
  DestroyRef,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../../core/services/auth.service';

export const passwordMatchValidator: ValidatorFn = (
  control: AbstractControl
): ValidationErrors | null => {
  const password = control.get('password')?.value;
  const confirmPassword = control.get('confirmPassword')?.value;

  if (!password || !confirmPassword) {
    return null;
  }

  return password === confirmPassword ? null : { passwordMismatch: true };
};

/** Initial role from the `role` query param; anything other than `tutor` means student. */
const initialRoleFrom = (param: string | null): 'Student' | 'Tutor' =>
  param?.trim().toLowerCase() === 'tutor' ? 'Tutor' : 'Student';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './register.component.html',
  styleUrl: './register.component.css'
})
export class RegisterComponent implements AfterViewInit {
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly googleBtn = viewChild<ElementRef<HTMLElement>>('googleBtn');
  readonly isLoading = signal(false);
  readonly errorMessage = signal<string | null>(null);

  readonly registerForm = new FormGroup(
    {
      fullName: new FormControl('', [Validators.required, Validators.minLength(2)]),
      email: new FormControl('', [Validators.required, Validators.email]),
      password: new FormControl('', [Validators.required, Validators.minLength(6)]),
      confirmPassword: new FormControl('', [Validators.required]),
      role: new FormControl<'Student' | 'Tutor'>(
        initialRoleFrom(this.route.snapshot.queryParamMap.get('role')),
        [Validators.required]
      )
    },
    { validators: passwordMatchValidator }
  );

  ngAfterViewInit(): void {
    const btnElem = this.googleBtn()?.nativeElement;
    if (btnElem) {
      this.authService.renderGoogleButton(btnElem, (credential) =>
        this.onGoogleRegister(credential)
      );
    }
  }

  setRole(role: 'Student' | 'Tutor'): void {
    this.registerForm.get('role')?.setValue(role);
  }

  onSubmit(): void {
    if (this.registerForm.invalid) {
      this.registerForm.markAllAsTouched();
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set(null);

    const { fullName, email, password, role } = this.registerForm.getRawValue();

    this.authService
      .register({
        fullName: fullName!.trim(),
        email: email!.trim(),
        password: password!,
        role: role || 'Student'
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isLoading.set(false);
          this.router.navigateByUrl('/sessions');
        },
        error: (err) => {
          this.isLoading.set(false);
          const message =
            err.error?.description ||
            err.error?.message ||
            'Registration failed. Please check your data and try again.';
          this.errorMessage.set(message);
        }
      });
  }

  onGoogleRegister(credential: string): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    const role = this.registerForm.get('role')?.value || 'Student';

    this.authService
      .loginWithGoogle({ credential, role })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isLoading.set(false);
          this.router.navigateByUrl('/sessions');
        },
        error: (err) => {
          this.isLoading.set(false);
          const message =
            err.error?.description ||
            err.error?.message ||
            'Google Sign-Up failed. Please try again.';
          this.errorMessage.set(message);
        }
      });
  }
}
