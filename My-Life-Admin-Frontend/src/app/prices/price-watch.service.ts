import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { PriceWatchDto } from '../models/price-watch.dto';

@Injectable({ providedIn: 'root' })
export class PriceWatchService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/api/prices/`;

  getAll(): Observable<PriceWatchDto[]> {
    return this.http.get<PriceWatchDto[]>(this.url);
  }

  add(url: string): Observable<PriceWatchDto> {
    return this.http.post<PriceWatchDto>(this.url, { url });
  }

  check(id: number): Observable<PriceWatchDto> {
    return this.http.post<PriceWatchDto>(`${this.url}${id}/check`, null);
  }

  delete(id: number): Observable<void> {
    return this.http.delete<void>(`${this.url}${id}`);
  }
}
