import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { PromptChipsComponent } from '../../../tutors/components/prompt-chips/prompt-chips.component';
import { SemanticSearchBarComponent } from '../../../tutors/components/semantic-search-bar/semantic-search-bar.component';

@Component({
  selector: 'app-landing',
  standalone: true,
  imports: [RouterLink, SemanticSearchBarComponent, PromptChipsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './landing.component.html',
  styleUrl: './landing.component.css',
})
export class LandingComponent {
  private readonly router = inject(Router);

  /** Text typed in the hero search bar. */
  readonly query = signal('');

  onSearch(query: string): void {
    const trimmed = query.trim();
    if (!trimmed) {
      return;
    }
    void this.router.navigate(['/tutors/search'], { queryParams: { q: trimmed } });
  }

  onPromptSelected(prompt: string): void {
    this.query.set(prompt);
    this.onSearch(prompt);
  }
}
