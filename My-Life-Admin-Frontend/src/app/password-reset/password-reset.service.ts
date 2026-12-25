import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

@Injectable({ providedIn: 'root' })
export class PasswordResetService {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/api/auth`;

  requestLink(email: string): Observable<void> {
    return this.http.post<void>(`${this.url}/forgot-password`, { email });
  }

  reset(token: string, newPassword: string): Observable<void> {
    return this.http.post<void>(`${this.url}/reset-password`, { token, newPassword });
  }
}
