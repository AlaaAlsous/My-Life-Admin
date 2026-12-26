import {
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  inject,
  input,
  output,
  viewChild,
} from '@angular/core';

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled])';

@Component({
  selector: 'app-dialog',
  template: `
    <div
      class="fixed inset-0 z-55 flex items-end justify-center bg-plum/60 p-dialog backdrop-blur-sm sm:items-center"
      role="presentation"
      (click)="closeOnBackdrop() && closed.emit()"
      (keydown.escape)="closed.emit()"
      (keydown.tab)="trapFocus($event)"
      (keydown.shift.tab)="trapFocus($event)"
    >
      <div
        #panel
        [class]="size() === 'small' ? 'max-w-sm' : 'max-w-lg'"
        class="max-h-full w-full overflow-y-auto overscroll-contain rounded-card bg-white p-5 shadow-card ring-1 ring-border-soft outline-none sm:p-7"
        role="dialog"
        aria-modal="true"
        aria-labelledby="dialog-heading"
        tabindex="-1"
        (click)="$event.stopPropagation()"
      >
        <div class="flex items-start justify-between gap-4">
          <h2 id="dialog-heading" class="min-w-0 wrap-anywhere text-plum">{{ heading() }}</h2>
          <button
            type="button"
            class="-mt-1 -mr-1 inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-full text-2xl leading-none text-text-muted hover:bg-surface-muted hover:text-text"
            aria-label="Close"
            (click)="closed.emit()"
          >
            <span aria-hidden="true">&times;</span>
          </button>
        </div>
        <ng-content />
      </div>
    </div>
  `,
})
export class Dialog {
  readonly heading = input.required<string>();
  readonly size = input<'small' | 'normal'>('normal');
  readonly closeOnBackdrop = input(true);

  readonly closed = output<void>();

  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');

  constructor() {
    const previouslyFocused = document.activeElement as HTMLElement | null;

    afterNextRender(() => {
      const panel = this.panel().nativeElement;
      (panel.querySelector<HTMLElement>('[data-autofocus]') ?? panel).focus();
    });
    inject(DestroyRef).onDestroy(() => previouslyFocused?.focus());
  }

  protected trapFocus(event: Event): void {
    const panel = this.panel().nativeElement;
    const items = Array.from(panel.querySelectorAll<HTMLElement>(FOCUSABLE));
    const active = document.activeElement;
    const backwards = (event as KeyboardEvent).shiftKey;

    if (backwards && (active === items[0] || active === panel)) {
      event.preventDefault();
      items.at(-1)?.focus();
    } else if (!backwards && active === items.at(-1)) {
      event.preventDefault();
      items[0].focus();
    }
  }
}
