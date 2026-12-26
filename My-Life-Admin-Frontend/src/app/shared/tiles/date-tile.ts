import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';

@Component({
  selector: 'app-date-tile',
  imports: [DatePipe],
  template: `
    <span
      aria-hidden="true"
      class="flex h-12 w-12 flex-col items-center justify-center rounded-control bg-blush/40 leading-none"
    >
      <span class="text-[0.6875rem] font-semibold text-primary uppercase">{{
        date() | date: 'MMM'
      }}</span>
      <span class="mt-1 text-lg font-semibold text-plum">{{ date() | date: 'd' }}</span>
    </span>
  `,
})
export class DateTile {
  readonly date = input.required<string>();
}
