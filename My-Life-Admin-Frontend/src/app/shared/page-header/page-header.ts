import { Component, input } from '@angular/core';

@Component({
  selector: 'app-page-header',
  template: `
    <div class="flex flex-wrap items-center justify-between gap-x-6 gap-y-4">
      <div class="min-w-0">
        <h1 class="text-plum">{{ heading() }}</h1>
        <p class="mt-1 text-text-muted">{{ subheading() }}</p>
      </div>
      <ng-content />
    </div>
  `,
})
export class PageHeader {
  readonly heading = input.required<string>();
  readonly subheading = input.required<string>();
}
