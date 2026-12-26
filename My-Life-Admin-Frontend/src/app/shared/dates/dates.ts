const DAY_MS = 24 * 60 * 60 * 1000;
export const SOON_DAYS = 30;

function dayNumber(date: Date): number {
  return Math.round(Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()) / DAY_MS);
}

export function daysUntil(value: string, now: Date = new Date()): number {
  return dayNumber(new Date(value)) - dayNumber(now);
}

export function dueLabel(value: string, now: Date = new Date()): string {
  const days = daysUntil(value, now);

  if (days === 0) return 'Today';
  if (days === 1) return 'Tomorrow';
  if (days === -1) return 'Expired yesterday';

  return days > 0 ? `In ${duration(days)}` : `Expired ${duration(-days)} ago`;
}

function duration(days: number): string {
  if (days < 60) return `${days} days`;

  const months = Math.round(days / 30.44);
  if (months < 24) return `${months} months`;

  return `${Math.floor(months / 12)} years`;
}

export function toDateInput(value: string | null): string {
  if (!value) return '';

  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';

  const pad = (n: number) => n.toString().padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

// Noon keeps the same calendar day in nearby time zones. An unchanged day keeps its original time.
export function fromDateInput(value: string, original: string | null = null): string | null {
  if (!value) return null;

  if (original && toDateInput(original) === value) {
    return new Date(original).toISOString();
  }

  const date = new Date(`${value}T12:00:00`);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}
