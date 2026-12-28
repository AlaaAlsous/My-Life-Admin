import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';
import { LoginResponse, LoginService } from '../login/login.service';
import { environment } from '../../environments/environment';

export interface RegisterRequest {
  name: string;
  email: string;
  password: string;
  code?: string;
}

export interface RegistrationInfo {
  codeRequired: boolean;
  closed: boolean;
}

@Injectable({ providedIn: 'root' })
export class RegisterService {
  private readonly http = inject(HttpClient);
  private readonly loginService = inject(LoginService);
  private readonly url = `${environment.apiUrl}/api/auth/register`;
  private readonly infoUrl = `${environment.apiUrl}/api/auth/registration`;

  getInfo(): Observable<RegistrationInfo> {
    return this.http.get<RegistrationInfo>(this.infoUrl);
  }

  // Registers the user and then logs in, so they land on the dashboard right away.
  register(request: RegisterRequest): Observable<LoginResponse> {
    return this.http
      .post(this.url, request)
      .pipe(
        switchMap(() =>
          this.loginService.login({ email: request.email, password: request.password }),
        ),
      );
  }
}
