const OPTIONS = [
  { label: '1 day before', months: 0, days: 1 },
  { label: '1 week before', months: 0, days: 7 },
  { label: '1 month before', months: 1, days: 0 },
  { label: '3 months before', months: 3, days: 0 },
  { label: '6 months before', months: 6, days: 0 },
];
const ONE_DAY = 0;
const ONE_WEEK = 1;

export const CUSTOM_REMINDER = OPTIONS.length;

export interface ReminderOption {
  index: number;
  label: string;
}

// A time that has already passed would send the email at once, so it is left out.
export function reminderOptionsFor(eventDate: string): ReminderOption[] {
  return [
    ...OPTIONS.map(({ label }, index) => ({ index, label })).filter(({ index }) =>
      isFuture(dateBefore(eventDate, index)),
    ),
    { index: CUSTOM_REMINDER, label: 'Custom date and time' },
  ];
}

export function suggestedReminder(eventDate: string): number | null {
  return [ONE_WEEK, ONE_DAY].find((index) => isFuture(dateBefore(eventDate, index))) ?? null;
}

/** Returns null when the time is missing or has passed. */
export function reminderDate(eventDate: string, option: number, custom: string): string | null {
  const date = option === CUSTOM_REMINDER ? new Date(custom) : dateBefore(eventDate, option);
  return isFuture(date) ? date.toISOString() : null;
}

function isFuture(date: Date): boolean {
  return date.getTime() > Date.now();
}

function dateBefore(eventDate: string, index: number): Date {
  const { months, days } = OPTIONS[index];
  const date = new Date(eventDate);
  const dayOfMonth = date.getDate();

  date.setMonth(date.getMonth() - months);
  if (date.getDate() !== dayOfMonth) {
    date.setDate(0);
  }

  date.setDate(date.getDate() - days);
  return date;
}
