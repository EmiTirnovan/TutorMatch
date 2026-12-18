import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ChartConfiguration } from 'chart.js';
import { ChartCardComponent } from '../../../src/app/features/analytics/components/chart-card/chart-card.component';
import { PeriodSelectorComponent } from '../../../src/app/features/analytics/components/period-selector/period-selector.component';
import { AnalyticsPeriod } from '../../../src/app/core/models/analytics.models';

const barConfig = (values: number[]): ChartConfiguration =>
  ({ type: 'bar', data: { labels: values.map(String), datasets: [{ data: values }] }, options: {} }) as ChartConfiguration;

const doughnutConfig: ChartConfiguration = {
  type: 'doughnut',
  data: { labels: ['a'], datasets: [{ data: [1] }] },
} as ChartConfiguration;

@Component({
  standalone: true,
  imports: [ChartCardComponent],
  template: `
    @if (visible()) {
      <app-chart-card title="Test chart" subtitle="Weekly" [config]="config()" testId="test-chart" />
    }
  `,
})
class HostComponent {
  readonly visible = signal(true);
  readonly config = signal<ChartConfiguration>(barConfig([1, 2]));
}

describe('ChartCardComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let chartFake: { data: unknown; options: unknown; update: ReturnType<typeof vi.fn>; destroy: ReturnType<typeof vi.fn> };

  const card = (): ChartCardComponent | null => {
    const debug = fixture.debugElement.query((d) => d.componentInstance instanceof ChartCardComponent);
    return (debug?.componentInstance as ChartCardComponent) ?? null;
  };

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  beforeEach(() => {
    chartFake = { data: null, options: null, update: vi.fn(), destroy: vi.fn() };
    // jsdom cannot draw on a canvas, so no real Chart is created; tests inject a fake instance instead.
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    TestBed.configureTestingModule({ imports: [HostComponent] });
  });

  afterEach(() => vi.restoreAllMocks());

  it('Given_Config_When_Rendering_Then_ShowsTitleSubtitleAndAccessibleCanvas', async () => {
    await render();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('h3')?.textContent).toContain('Test chart');
    expect(el.textContent).toContain('Weekly');
    expect(el.querySelector('canvas')?.getAttribute('aria-label')).toBe('Test chart');
    expect(card()?.chartInstance).toBeNull();
  });

  it('Given_ConfigChange_When_SameType_Then_UpdatesExistingChartInPlace', async () => {
    await render();
    const component = card()!;
    const internals = component as unknown as { chart: unknown; chartType: string | null };
    internals.chart = chartFake;
    internals.chartType = 'bar';

    fixture.componentInstance.config.set(barConfig([3, 4, 5]));
    fixture.detectChanges();
    await fixture.whenStable();

    expect(chartFake.update).toHaveBeenCalledTimes(1);
    expect((chartFake.data as ChartConfiguration['data']).labels).toEqual(['3', '4', '5']);
    expect(chartFake.destroy).not.toHaveBeenCalled();
  });

  it('Given_ConfigChange_When_TypeDiffers_Then_DestroysPreviousChart', async () => {
    await render();
    const component = card()!;
    const internals = component as unknown as { chart: unknown; chartType: string | null };
    internals.chart = chartFake;
    internals.chartType = 'bar';

    fixture.componentInstance.config.set(doughnutConfig);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(chartFake.destroy).toHaveBeenCalledTimes(1);
    expect(component.chartInstance).toBeNull();
  });

  it('Given_Chart_When_ComponentIsDestroyed_Then_DestroysChartInstance', async () => {
    await render();
    const internals = card() as unknown as { chart: unknown };
    internals.chart = chartFake;

    fixture.componentInstance.visible.set(false);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(chartFake.destroy).toHaveBeenCalledTimes(1);
  });
});

describe('PeriodSelectorComponent', () => {
  @Component({
    standalone: true,
    imports: [PeriodSelectorComponent],
    template: `<app-period-selector [(value)]="period" />`,
  })
  class PeriodHostComponent {
    readonly period = signal<AnalyticsPeriod>('30d');
  }

  it('Given_Options_When_Clicking_Then_UpdatesBoundPeriod', async () => {
    TestBed.configureTestingModule({ imports: [PeriodHostComponent] });
    const fixture = TestBed.createComponent(PeriodHostComponent);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    const labels = Array.from(el.querySelectorAll('button')).map((b) => b.textContent?.trim());
    expect(labels).toEqual(['30 days', '3 months', '12 months', 'All time']);
    expect(el.querySelector('[data-testid="period-30d"]')?.getAttribute('aria-pressed')).toBe('true');

    (el.querySelector('[data-testid="period-all"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.componentInstance.period()).toBe('all');
    expect(el.querySelector('[data-testid="period-all"]')?.getAttribute('aria-pressed')).toBe('true');
  });
});
