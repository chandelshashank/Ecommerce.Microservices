import { Component } from '@angular/core';
import { AuthService } from '@core/services/auth.service';
import { CartService } from '@core/services/cart.service';

@Component({
  selector: 'app-navbar',
  template: `
    <nav class="navbar">
      <div class="container navbar-inner">
        <a routerLink="/products" class="brand">
          <span class="material-icons">storefront</span>
          <span>EcomStore</span>
        </a>

        <div class="nav-links">
          <a routerLink="/products" routerLinkActive="active">Products</a>
          <a routerLink="/cart" routerLinkActive="active" class="cart-link">
            <span class="material-icons">shopping_cart</span>
            <span *ngIf="cartService.itemCount > 0" class="cart-badge">{{ cartService.itemCount }}</span>
          </a>
          <ng-container *ngIf="authService.isLoggedIn; else loginLinks">
            <a routerLink="/orders" routerLinkActive="active">My Orders</a>
            <span class="user-email">{{ authService.email }}</span>
            <button class="btn btn-outline btn-sm" (click)="authService.logout()">Logout</button>
          </ng-container>
          <ng-template #loginLinks>
            <a routerLink="/login" routerLinkActive="active">Login</a>
            <a routerLink="/register" routerLinkActive="active" class="btn btn-primary btn-sm">Sign Up</a>
          </ng-template>
        </div>
      </div>
    </nav>
  `,
  styles: [`
    .navbar {
      background: #fff; border-bottom: 1px solid #e0e0e0; position: sticky; top: 0; z-index: 100;
    }
    .navbar-inner {
      display: flex; align-items: center; justify-content: space-between;
      height: 60px;
    }
    .brand {
      display: flex; align-items: center; gap: 8px; font-size: 20px;
      font-weight: 700; color: #1976d2; text-decoration: none;
    }
    .nav-links {
      display: flex; align-items: center; gap: 20px; font-size: 14px;
    }
    .nav-links a { color: #424242; font-weight: 500; text-decoration: none; }
    .nav-links a.active, .nav-links a:hover { color: #1976d2; }
    .cart-link { position: relative; }
    .cart-badge {
      position: absolute; top: -8px; right: -10px; background: #ff6f00;
      color: #fff; font-size: 11px; width: 18px; height: 18px;
      border-radius: 50%; display: flex; align-items: center; justify-content: center;
    }
    .user-email { color: #757575; font-size: 13px; }
    .btn-sm { padding: 6px 14px; font-size: 13px; }
  `]
})
export class NavbarComponent {
  constructor(public authService: AuthService, public cartService: CartService) {}
}
