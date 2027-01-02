import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { PriceWatchDto } from '../models/price-watch.dto';
import { SettingsService } from '../settings/settings.service';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { PageHeader } from '../shared/page-header/page-header';
import { EmptyState } from '../shared/states/empty-state';
import { ErrorState } from '../shared/states/error-state';
import { LoadingState } from '../shared/states/loading-state';
import { PriceWatchService } from './price-watch.service';

@Component({
  selector: 'app-prices-page',
  imports: [DatePipe, EmptyState, ErrorState, LoadingState, PageHeader, RouterLink],
  templateUrl: './prices-page.html',
})
export class PricesPage {
  private readonly priceWatchService = inject(PriceWatchService);
  private readonly confirmation = inject(ConfirmationService);

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly watches = signal<PriceWatchDto[]>([]);

  protected readonly emailsOff = signal(false);

  protected readonly link = signal('');
  protected readonly adding = signal(false);
  protected readonly added = signal<PriceWatchDto | null>(null);
  protected readonly addError = signal<string | null>(null);

  protected readonly checkingId = signal<number | null>(null);
  protected readonly actionError = signal<string | null>(null);

  constructor() {
    this.load();
    inject(SettingsService)
      .getSettings()
      .subscribe({
        next: (settings) => this.emailsOff.set(!settings.emailNotifications),
        // The page works without the hint.
        error: () => undefined,
      });
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.priceWatchService
      .getAll()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (watches) => this.watches.set(watches),
        error: () => this.failed.set(true),
      });
  }

  protected add(): void {
    const link = this.link().trim();
    if (this.adding()) return;

    this.added.set(null);
    this.addError.set(null);
    if (!link) {
      this.addError.set('Paste the link to a product first.');
      return;
    }

    this.adding.set(true);
    this.priceWatchService
      .add(link)
      .pipe(finalize(() => this.adding.set(false)))
      .subscribe({
        next: (watch) => {
          this.added.set(watch);
          if (this.failed()) {
            this.load();
          } else {
            this.watches.update((watches) => [watch, ...watches]);
          }
          this.link.set('');
        },
        error: (err: HttpErrorResponse) =>
          this.addError.set(this.toMessage(err, 'Could not add the product. Please try again.')),
      });
  }

  protected check(watch: PriceWatchDto): void {
    if (this.checkingId() !== null) return;

    this.actionError.set(null);
    this.checkingId.set(watch.id);
    this.priceWatchService
      .check(watch.id)
      .pipe(finalize(() => this.checkingId.set(null)))
      .subscribe({
        next: (checked) =>
          this.watches.update((watches) => watches.map((w) => (w.id === checked.id ? checked : w))),
        error: (err: HttpErrorResponse) => {
          if (err.status === 404) {
            this.watches.update((watches) => watches.filter((w) => w.id !== watch.id));
            this.actionError.set(`You no longer watch "${watch.title}".`);
            return;
          }

          this.actionError.set(this.toMessage(err, 'Could not check the price. Please try again.'));
        },
      });
  }

  protected remove(watch: PriceWatchDto): void {
    void this.confirmation.confirm({
      title: 'Stop watching?',
      description: `You will not get any more emails about the price of "${watch.title}".`,
      confirmLabel: 'Stop watching',
      destructive: true,
      onConfirm: () => {
        this.actionError.set(null);
        this.priceWatchService.delete(watch.id).subscribe({
          next: () => {
            this.watches.update((watches) => watches.filter((w) => w.id !== watch.id));
            if (this.added()?.id === watch.id) this.added.set(null);
          },
          error: () => this.actionError.set('Could not remove the product. Please try again.'),
        });
      },
    });
  }

  protected formatPrice(price: number, currency: string | null): string {
    const number = price.toLocaleString('en-US', {
      minimumFractionDigits: Number.isInteger(price) ? 0 : 2,
      maximumFractionDigits: 2,
    });
    return currency ? `${number} ${currency}` : number;
  }

  protected shopName(url: string): string {
    return new URL(url).hostname.replace(/^www\./, '');
  }

  private toMessage(err: HttpErrorResponse, fallback: string): string {
    if (err.status === 429) return 'That was many requests at once. Wait a minute and try again.';

    return (err.status === 400 && err.error?.error) || fallback;
  }
}
