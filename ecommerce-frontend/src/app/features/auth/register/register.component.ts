import { Component } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '@core/services/auth.service';

@Component({
  selector: 'app-register',
  template: `
    <div class="auth-page">
      <div class="card auth-card">
        <h2>Create Account</h2>
        <p class="subtitle">Join EcomStore today</p>

        <form [formGroup]="form" (ngSubmit)="onSubmit()">
          <div class="form-group">
            <label for="fullName">Full Name</label>
            <input id="fullName" type="text" formControlName="fullName" placeholder="John Doe">
          </div>
          <div class="form-group">
            <label for="email">Email</label>
            <input id="email" type="email" formControlName="email" placeholder="you@example.com">
          </div>
          <div class="form-group">
            <label for="password">Password</label>
            <input id="password" type="password" formControlName="password" placeholder="Min 6 characters">
          </div>

          <p *ngIf="error" class="error-text">{{ error }}</p>

          <button type="submit" class="btn btn-primary full-width" [disabled]="form.invalid || loading">
            {{ loading ? 'Creating account...' : 'Sign Up' }}
          </button>
        </form>

        <p class="switch-link">
          Already have an account? <a routerLink="/login">Sign in</a>
        </p>
      </div>
    </div>
  `,
  styles: [`
    .auth-page { display: flex; justify-content: center; padding-top: 60px; }
    .auth-card { padding: 40px; width: 400px; }
    .auth-card h2 { margin-bottom: 4px; }
    .subtitle { color: #757575; margin-bottom: 24px; font-size: 14px; }
    .full-width { width: 100%; justify-content: center; }
    .switch-link { text-align: center; margin-top: 16px; font-size: 14px; }
  `]
})
export class RegisterComponent {
  form: FormGroup;
  loading = false;
  error = '';

  constructor(private fb: FormBuilder, private auth: AuthService, private router: Router) {
    this.form = this.fb.group({
      fullName: ['', Validators.required],
      email: ['', [Validators.required, Validators.email]],
      password: ['', [Validators.required, Validators.minLength(6)]]
    });
  }

  onSubmit(): void {
    if (this.form.invalid) return;
    this.loading = true;
    this.error = '';

    this.auth.register(this.form.value).subscribe({
      next: res => {
        this.loading = false;
        if (res.success) {
          this.router.navigate(['/products']);
        } else {
          this.error = res.errors?.join(', ') || res.message;
        }
      },
      error: err => {
        this.loading = false;
        this.error = err.error?.errors?.join(', ') || err.error?.message || 'Registration failed.';
      }
    });
  }
}
