import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  inject,
  signal,
} from '@angular/core';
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
export class LandingComponent implements AfterViewInit {
  private readonly router = inject(Router);
  private readonly elementRef = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly destroyRef = inject(DestroyRef);

  /** Text typed in the hero search bar. */
  readonly query = signal('');

  /** Mouse-tracking radial spotlight coordinates inside the hero section. */
  readonly spotlightX = signal('50%');
  readonly spotlightY = signal('40%');

  ngAfterViewInit(): void {
    const host = this.elementRef.nativeElement;
    const revealElements = Array.from(host.querySelectorAll<HTMLElement>('.bento-reveal'));
    if (revealElements.length === 0) {
      return;
    }

    const prefersReducedMotion =
      typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    if (typeof IntersectionObserver === 'undefined' || prefersReducedMotion) {
      revealElements.forEach((el) => el.classList.add('is-visible'));
      return;
    }

    const observer = new IntersectionObserver(
      (entries, obs) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            entry.target.classList.add('is-visible');
            obs.unobserve(entry.target);
          }
        }
      },
      { threshold: 0.15, rootMargin: '0px 0px -40px 0px' },
    );

    revealElements.forEach((el) => observer.observe(el));
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  onHeroMouseMove(event: MouseEvent): void {
    const target = event.currentTarget as HTMLElement | null;
    if (!target) {
      return;
    }

    const rect = target.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) {
      return;
    }

    const x = ((event.clientX - rect.left) / rect.width) * 100;
    const y = ((event.clientY - rect.top) / rect.height) * 100;
    this.spotlightX.set(`${x.toFixed(2)}%`);
    this.spotlightY.set(`${y.toFixed(2)}%`);
  }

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

  scrollToFeatures(event: Event): void {
    event.preventDefault();
    const target = this.elementRef.nativeElement.querySelector('#features');
    if (target && typeof target.scrollIntoView === 'function') {
      target.scrollIntoView({ behavior: 'smooth' });
    }
  }
}
