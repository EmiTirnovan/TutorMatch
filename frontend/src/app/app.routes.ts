import { Routes } from '@angular/router';
import { TutorProfileComponent } from './features/tutors/components/tutor-profile/tutor-profile.component';
import { AvailabilityEditorComponent } from './features/tutors/components/availability-editor/availability-editor.component';
import { SearchTutorsComponent } from './features/tutors/components/search-tutors/search-tutors.component';
import { MySessionsComponent } from './features/sessions/components/my-sessions/my-sessions.component';
import { LoginComponent } from './features/auth/components/login/login.component';
import { RegisterComponent } from './features/auth/components/register/register.component';
import { authGuard } from './core/guards/auth.guard';
import { roleGuard } from './core/guards/role.guard';
import { landingGuard } from './core/guards/landing.guard';
import { LandingComponent } from './features/landing/components/landing/landing.component';
import { TutorChatComponent } from './features/chat/components/tutor-chat/tutor-chat.component';
import { EditProfileComponent } from './features/tutors/components/edit-profile/edit-profile.component';

export const routes: Routes = [
  { path: '', component: LandingComponent, canActivate: [landingGuard], pathMatch: 'full' },
  { path: 'login', component: LoginComponent },
  { path: 'register', component: RegisterComponent },
  { path: 'tutors/search', component: SearchTutorsComponent },
  { path: 'assistant', component: TutorChatComponent, canActivate: [authGuard] },
  { path: 'profile', component: EditProfileComponent, canActivate: [authGuard] },
  { path: 'profile/edit', component: EditProfileComponent, canActivate: [authGuard] },
  {
    path: 'availability',
    component: AvailabilityEditorComponent,
    canActivate: [authGuard, roleGuard(['tutor'])],
  },
  { path: 'tutors/:id', component: TutorProfileComponent },
  {
    path: 'tutors/:id/availability',
    component: AvailabilityEditorComponent,
    canActivate: [authGuard, roleGuard(['tutor'])],
  },
  { path: 'sessions', component: MySessionsComponent, canActivate: [authGuard] },
  {
    path: 'analytics',
    loadComponent: () =>
      import('./features/analytics/components/analytics-page/analytics-page.component').then(
        (m) => m.AnalyticsPageComponent,
      ),
    canActivate: [authGuard],
  },
  { path: 'sessions/my', redirectTo: 'sessions' },
  { path: 'my-sessions', redirectTo: 'sessions' },
  { path: '**', redirectTo: '' },
];
