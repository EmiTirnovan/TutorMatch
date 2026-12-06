import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SuggestedTutorDto } from '../../../../core/models/tutor-chat.models';

export function initials(name: string): string {
  return name
    .split(' ')
    .filter(Boolean)
    .map((part) => part.charAt(0).toUpperCase())
    .slice(0, 2)
    .join('');
}

@Component({
  selector: 'app-suggested-tutor-card',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <a class="card-link" [routerLink]="['/tutors', tutor().tutorId]">
      <span class="card-avatar" aria-hidden="true">{{ initials() }}</span>
      <span class="card-info">
        <strong class="card-name">{{ tutor().name }}</strong>
        <span class="card-meta">{{ tutor().hourlyRate }} RON / hour @if (tutor().subjects.length) { · {{ tutor().subjects.join(', ') }} }</span>
      </span>
      <span class="card-cta" aria-hidden="true">Profile →</span>
    </a>
  `,
  styleUrl: './suggested-tutor-card.component.css'
})
export class SuggestedTutorCardComponent {
  readonly tutor = input.required<SuggestedTutorDto>();
  readonly initials = computed(() => initials(this.tutor().name));
}
