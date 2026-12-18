import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import {
  ANALYTICS_PERIODS,
  AnalyticsPeriod,
  DEFAULT_ANALYTICS_PERIOD,
} from '../../../../core/models/analytics.models';

@Component({
  selector: 'app-period-selector',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="period-selector" role="group" aria-label="Reporting period">
      @for (option of options; track option.value) {
        <button
          type="button"
          class="period-option"
          [class.active]="value() === option.value"
          [attr.aria-pressed]="value() === option.value"
          [disabled]="disabled()"
          [attr.data-testid]="'period-' + option.value"
          (click)="select(option.value)"
        >
          {{ option.label }}
        </button>
      }
    </div>
  `,
  styles: `
    .period-selector {
      display: inline-flex;
      flex-wrap: wrap;
      gap: 0.25rem;
      padding: 0.25rem;
      background: var(--slate-100);
      border: 1px solid var(--slate-200);
      border-radius: var(--radius-md);
    }
    .period-option {
      padding: 0.4rem 0.875rem;
      font: inherit;
      font-size: 0.8125rem;
      font-weight: 500;
      color: var(--slate-500);
      background: transparent;
      border: none;
      border-radius: var(--radius-sm);
      cursor: pointer;
      transition: background-color 0.15s ease, color 0.15s ease;
    }
    .period-option:hover:not(:disabled) { color: var(--primary-900); }
    .period-option.active {
      color: var(--primary-900);
      background: var(--surface);
      box-shadow: var(--shadow-sm);
    }
    .period-option:focus-visible { outline: 2px solid var(--accent-500); outline-offset: 1px; }
    .period-option:disabled { opacity: 0.6; cursor: not-allowed; }
    @media (max-width: 600px) {
      .period-selector { display: flex; }
      .period-option { flex: 1 1 auto; }
    }
  `,
})
export class PeriodSelectorComponent {
  readonly value = model<AnalyticsPeriod>(DEFAULT_ANALYTICS_PERIOD);
  readonly disabled = input(false);
  readonly options = ANALYTICS_PERIODS;

  select(period: AnalyticsPeriod): void {
    if (period !== this.value()) {
      this.value.set(period);
    }
  }
}
