import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, tap } from 'rxjs';
import { environment } from '@env/environment';
import { ApiResponse, TokenResponse, LoginRequest, RegisterRequest } from '../models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly tokenKey = 'ecommerce_token';
  private readonly emailKey = 'ecommerce_email';
  private loggedIn$ = new BehaviorSubject<boolean>(this.hasToken());

  constructor(private http: HttpClient) {}

  get isLoggedIn$(): Observable<boolean> {
    return this.loggedIn$.asObservable();
  }

  get isLoggedIn(): boolean {
    return this.loggedIn$.value;
  }

  get token(): string | null {
    return localStorage.getItem(this.tokenKey);
  }

  get email(): string | null {
    return localStorage.getItem(this.emailKey);
  }

  login(request: LoginRequest): Observable<ApiResponse<TokenResponse>> {
    return this.http.post<ApiResponse<TokenResponse>>(`${environment.apiUrl}/auth/login`, request)
      .pipe(tap(res => {
        if (res.success && res.data) {
          this.storeToken(res.data);
        }
      }));
  }

  register(request: RegisterRequest): Observable<ApiResponse<TokenResponse>> {
    return this.http.post<ApiResponse<TokenResponse>>(`${environment.apiUrl}/auth/register`, request)
      .pipe(tap(res => {
        if (res.success && res.data) {
          this.storeToken(res.data);
        }
      }));
  }

  logout(): void {
    localStorage.removeItem(this.tokenKey);
    localStorage.removeItem(this.emailKey);
    this.loggedIn$.next(false);
  }

  private storeToken(data: TokenResponse): void {
    localStorage.setItem(this.tokenKey, data.token);
    localStorage.setItem(this.emailKey, data.email);
    this.loggedIn$.next(true);
  }

  private hasToken(): boolean {
    return !!localStorage.getItem(this.tokenKey);
  }
}
