/**
 * Chart colours are read from the Design System CSS variables (src/styles.css) so charts
 * follow the same palette as the rest of the app. Fallbacks keep charts readable when the
 * variables are missing (e.g. in unit tests).
 */
export interface ChartPalette {
  accent: string;
  accentSoft: string;
  success: string;
  warning: string;
  danger: string;
  muted: string;
  grid: string;
  text: string;
}

const FALLBACKS: ChartPalette = {
  accent: '#6366f1',
  accentSoft: '#e0e7ff',
  success: '#059669',
  warning: '#d97706',
  danger: '#dc2626',
  muted: '#94a3b8',
  grid: '#e2e8f0',
  text: '#64748b',
};

const VARIABLES: Record<keyof ChartPalette, string> = {
  accent: '--accent-500',
  accentSoft: '--accent-100',
  success: '--success-600',
  warning: '--warning-600',
  danger: '--danger-600',
  muted: '--slate-400',
  grid: '--slate-200',
  text: '--slate-500',
};

export function readChartPalette(root: Element | null = globalThis.document?.documentElement ?? null): ChartPalette {
  if (!root || typeof getComputedStyle !== 'function') {
    return { ...FALLBACKS };
  }

  const styles = getComputedStyle(root);
  const palette = { ...FALLBACKS };
  for (const key of Object.keys(VARIABLES) as (keyof ChartPalette)[]) {
    const value = styles.getPropertyValue(VARIABLES[key]).trim();
    if (value) {
      palette[key] = value;
    }
  }
  return palette;
}

/** Colour per session status, matching the badges used on the sessions page. */
export function statusColors(palette: ChartPalette): Record<string, string> {
  return {
    Booked: palette.accent,
    Completed: palette.success,
    Cancelled: palette.muted,
    LateCancelled: palette.danger,
  };
}

/** Formats an ISO bucket label ("2026-06-15" week or "2026-06" month) for chart axes. */
export function formatBucketLabel(label: string, granularity: 'Week' | 'Month'): string {
  const parts = label.split('-').map(Number);
  if (parts.length < 2 || parts.some(Number.isNaN)) {
    return label;
  }

  const [year, month, day = 1] = parts;
  const date = new Date(Date.UTC(year, month - 1, day));
  return granularity === 'Week'
    ? date.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', timeZone: 'UTC' })
    : date.toLocaleDateString('en-GB', { month: 'short', year: '2-digit', timeZone: 'UTC' });
}
