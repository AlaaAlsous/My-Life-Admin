import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthTokenService } from '../auth/auth-token.service';
import { DueBadge } from '../shared/dates/due-badge';
import { PageHeader } from '../shared/page-header/page-header';
import { DateTile } from '../shared/tiles/date-tile';
import { ErrorState } from '../shared/states/error-state';
import { LoadingState } from '../shared/states/loading-state';
import { DashboardService, DashboardSummary } from './dashboard.service';

@Component({
  selector: 'app-dashboard-page',
  imports: [DatePipe, DateTile, DueBadge, ErrorState, LoadingState, PageHeader, RouterLink],
  templateUrl: './dashboard-page.html',
})
export class DashboardPage {
  private readonly dashboardService = inject(DashboardService);

  protected readonly firstName = inject(AuthTokenService).getUserName()?.trim().split(/\s+/)[0];

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly summary = signal<DashboardSummary | null>(null);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.dashboardService.getSummary().subscribe({
      next: (summary) => {
        this.summary.set(summary);
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected stripExpires(title: string): string {
    return title.replace(/\s+expires$/i, '').trim() || title;
  }
}
