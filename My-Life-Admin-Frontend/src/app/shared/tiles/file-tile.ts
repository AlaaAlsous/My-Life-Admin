import { Component, computed, input } from '@angular/core';

@Component({
  selector: 'app-file-tile',
  template: `
    <span
      aria-hidden="true"
      class="flex h-12 w-12 items-center justify-center rounded-control bg-blush/40 text-xs font-bold text-primary"
      >{{ type() }}</span
    >
  `,
})
export class FileTile {
  readonly fileName = input.required<string>();

  protected readonly type = computed(
    () => /.\.([a-z0-9]{1,4})$/i.exec(this.fileName())?.[1].toUpperCase() ?? 'FILE',
  );
}
