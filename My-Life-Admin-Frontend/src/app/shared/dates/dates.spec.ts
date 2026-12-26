import { dueLabel, fromDateInput, toDateInput } from './dates';

describe('dates', () => {
  const now = new Date(2026, 11, 26, 23, 30);
  const on = (...parts: [number, number, number, number?]) => new Date(...parts).toISOString();

  it.each([
    [on(2026, 11, 26, 1), 'Today'],
    [on(2026, 11, 27, 0), 'Tomorrow'],
    [on(2026, 11, 25, 23), 'Expired yesterday'],
    [on(2026, 11, 30), 'In 4 days'],
    [on(2026, 11, 14), 'Expired 12 days ago'],
    [on(2027, 6, 14), 'In 7 months'],
    [on(2028, 11, 25), 'In 2 years'],
    [on(2031, 1, 3), 'In 4 years'],
  ])('describes %s as "%s"', (value, expected) => {
    expect(dueLabel(value, now)).toBe(expected);
  });

  it('keeps the calendar day when a date is edited', () => {
    const saved = fromDateInput('2027-07-13')!;

    expect(toDateInput(saved)).toBe('2027-07-13');
    expect(fromDateInput('2027-07-13', '2027-07-13T06:15:00Z')).toBe('2027-07-13T06:15:00.000Z');
    expect(fromDateInput('')).toBeNull();
    expect(toDateInput(null)).toBe('');
  });
});
