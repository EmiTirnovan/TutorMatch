import { ChangeDetectionStrategy, Component, ViewEncapsulation, inject } from '@angular/core';
import { UserContextService } from '../../../../core/services/user-context.service';
import { StudentAnalyticsComponent } from '../student-analytics/student-analytics.component';
import { TutorAnalyticsComponent } from '../tutor-analytics/tutor-analytics.component';

/** /analytics entry point: shows the dashboard that matches the signed-in user's role. */
@Component({
  selector: 'app-analytics-page',
  standalone: true,
  imports: [StudentAnalyticsComponent, TutorAnalyticsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  // Dashboard layout styles are shared by both child dashboards, so they are not encapsulated.
  encapsulation: ViewEncapsulation.None,
  styleUrl: './analytics-page.component.css',
  template: `
    <div class="container">
      @if (role() === 'tutor') {
        <app-tutor-analytics />
      } @else {
        <app-student-analytics />
      }
    </div>
  `,
})
export class AnalyticsPageComponent {
  readonly role = inject(UserContextService).currentRole;
}
