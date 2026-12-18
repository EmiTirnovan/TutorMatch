import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  input,
  untracked,
  viewChild,
} from '@angular/core';
import {
  ArcElement,
  BarController,
  BarElement,
  CategoryScale,
  Chart,
  ChartConfiguration,
  DoughnutController,
  Filler,
  Legend,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  Tooltip,
} from 'chart.js';

// Register only what the dashboards use, so the lazy analytics chunk stays small.
Chart.register(
  ArcElement,
  BarController,
  BarElement,
  CategoryScale,
  DoughnutController,
  Filler,
  Legend,
  LinearScale,
  LineController,
  LineElement,
  PointElement,
  Tooltip,
);

/**
 * Reusable card around a Chart.js canvas. It owns the Chart instance: the chart is updated in
 * place when the configuration changes and destroyed with the component (DestroyRef).
 */
@Component({
  selector: 'app-chart-card',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card chart-card" [attr.data-testid]="testId()">
      <header class="chart-card-header">
        <h3>{{ title() }}</h3>
        @if (subtitle()) {
          <p class="text-muted text-sm">{{ subtitle() }}</p>
        }
      </header>
      <div class="chart-canvas-wrapper" [style.height.px]="height()">
        <canvas #canvas role="img" [attr.aria-label]="title()"></canvas>
      </div>
      <ng-content />
    </section>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    .chart-card { height: 100%; padding: 1.25rem; }
    .chart-card-header { margin-bottom: 1rem; }
    .chart-card-header h3 { font-size: 1.0625rem; }
    .chart-canvas-wrapper { position: relative; width: 100%; }
    @media (max-width: 600px) {
      .chart-card { padding: 1rem; }
    }
  `,
})
export class ChartCardComponent {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
  readonly config = input.required<ChartConfiguration>();
  readonly height = input(260);
  readonly testId = input<string | null>(null);

  private readonly canvas = viewChild.required<ElementRef<HTMLCanvasElement>>('canvas');
  private chart: Chart | null = null;
  private chartType: ChartConfiguration['type'] | null = null;

  constructor() {
    effect(() => {
      const config = this.config();
      const canvas = this.canvas().nativeElement;
      untracked(() => this.render(canvas, config));
    });

    inject(DestroyRef).onDestroy(() => this.destroyChart());
  }

  /** Exposed for tests and for parents that need the live instance. */
  get chartInstance(): Chart | null {
    return this.chart;
  }

  private render(canvas: HTMLCanvasElement, config: ChartConfiguration): void {
    if (this.chart && this.chartType === config.type) {
      this.chart.data = config.data;
      this.chart.options = config.options ?? {};
      this.chart.update();
      return;
    }

    this.destroyChart();

    // Environments without canvas support (SSR, jsdom) cannot draw; the card still renders.
    if (!canvas.getContext('2d')) {
      return;
    }

    this.chart = new Chart(canvas, config);
    this.chartType = config.type;
  }

  private destroyChart(): void {
    this.chart?.destroy();
    this.chart = null;
    this.chartType = null;
  }
}
