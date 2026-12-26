import { Component, input, signal } from '@angular/core';

@Component({
  selector: 'app-show-password',
  template: `
    <button type="button" class="btn-link" (click)="toggle()">
      {{ shown() ? 'Hide password' : 'Show password' }}
    </button>
  `,
})
export class ShowPassword {
  readonly field = input.required<HTMLInputElement>();

  protected readonly shown = signal(false);

  protected toggle(): void {
    this.shown.update((shown) => !shown);
    this.field().type = this.shown() ? 'text' : 'password';
  }
}
