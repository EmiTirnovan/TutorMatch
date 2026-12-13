import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { CommonModule } from '@angular/common';
import { filter } from 'rxjs';
import { UserContextService } from './core/services/user-context.service';
import { AuthService } from './core/services/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, CommonModule],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly userContext = inject(UserContextService);
  readonly authService = inject(AuthService);

  readonly title = signal('TutorMatch');
  readonly userRole = this.userContext.currentRole;
  readonly tutorId = this.userContext.tutorId;
  readonly studentId = this.userContext.studentId;
  readonly activeUserName = this.userContext.currentUserName;
  readonly isAuthenticated = this.authService.isAuthenticated;
  readonly currentUser = this.authService.currentUser;
  readonly isLandingRoute = signal(this.isRootUrl(this.router.url));

  constructor() {
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((event) => {
        this.isLandingRoute.set(this.isRootUrl(event.urlAfterRedirects));
      });
  }

  logout(): void {
    this.authService.logout();
  }

  private isRootUrl(url: string): boolean {
    const cleanPath = (url || '/').split('?')[0].split('#')[0];
    return cleanPath === '' || cleanPath === '/';
  }
}
