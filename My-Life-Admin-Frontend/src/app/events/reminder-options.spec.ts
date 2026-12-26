import {
  CUSTOM_REMINDER,
  reminderDate,
  reminderOptionsFor,
  suggestedReminder,
} from './reminder-options';

describe('reminder options', () => {
  beforeEach(() => {
    vi.useFakeTimers({ now: new Date(2027, 0, 1, 12) });
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  const on = (month: number, day: number) => new Date(2027, month, day, 12).toISOString();
  const labels = (date: string) => reminderOptionsFor(date).map((option) => option.label);

  it('leaves out times that have passed', () => {
    expect(labels(on(0, 5))).toEqual(['1 day before', 'Custom date and time']);
    expect(labels(on(11, 1)).length).toBe(6);
  });

  it('suggests a week before, then a day, then nothing', () => {
    expect(suggestedReminder(on(5, 1))).toBe(1);
    expect(suggestedReminder(on(0, 5))).toBe(0);
    expect(suggestedReminder(on(0, 1))).toBeNull();
  });

  it('stays in the month before when that month is shorter', () => {
    expect(reminderDate(on(2, 31), 2, '')).toBe(on(1, 28));
  });

  it('accepts only a custom time that has not passed', () => {
    expect(reminderDate(on(5, 1), CUSTOM_REMINDER, '2027-02-01T09:00')).toBe(
      new Date(2027, 1, 1, 9).toISOString(),
    );
    expect(reminderDate(on(5, 1), CUSTOM_REMINDER, '2026-02-01T09:00')).toBeNull();
    expect(reminderDate(on(5, 1), CUSTOM_REMINDER, '')).toBeNull();
  });
});
