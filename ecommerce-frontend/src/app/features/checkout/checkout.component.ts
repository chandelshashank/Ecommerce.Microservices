import { Component, OnInit } from '@angular/core';
import { Router } from '@angular/router';
import { CartService } from '@core/services/cart.service';
import { OrderService } from '@core/services/order.service';
import { AuthService } from '@core/services/auth.service';
import { CartItem } from '@core/models';
import { forkJoin } from 'rxjs';

@Component({
  selector: 'app-checkout',
  template: `
    <h1 style="margin-bottom: 24px;">Checkout</h1>

    <div *ngIf="items.length === 0" class="empty">
      <p>Your cart is empty. <a routerLink="/products">Continue shopping</a></p>
    </div>

    <div *ngIf="items.length > 0" class="checkout-layout">
      <div class="card order-summary">
        <h3>Order Summary</h3>
        <div *ngFor="let item of items" class="summary-item">
          <span>{{ item.product.name }} × {{ item.quantity }}</span>
          <span>₹{{ item.product.price * item.quantity | number:'1.2-2' }}</span>
        </div>
        <hr>
        <div class="summary-item total-row">
          <strong>Total</strong>
          <strong>₹{{ cartService.totalAmount | number:'1.2-2' }}</strong>
        </div>
      </div>

      <div class="card payment-section">
        <h3>Payment</h3>
        <p class="info-text">
          Orders are processed asynchronously. Stock is reserved via our inventory service
          and payment is processed automatically through our secure pipeline.
        </p>

        <p *ngIf="error" class="error-text">{{ error }}</p>
        <p *ngIf="success" class="success-text">{{ success }}</p>

        <button class="btn btn-primary full-width"
                [disabled]="processing"
                (click)="placeOrders()">
          <span class="material-icons" style="font-size:18px">lock</span>
          {{ processing ? 'Processing...' : 'Place Order & Pay' }}
        </button>
      </div>
    </div>
  `,
  styles: [`
    .checkout-layout { display: grid; grid-template-columns: 1.4fr 1fr; gap: 24px; }
    .order-summary, .payment-section { padding: 24px; }
    .order-summary h3, .payment-section h3 { margin-bottom: 16px; }
    .summary-item { display: flex; justify-content: space-between; padding: 8px 0; font-size: 14px; }
    .total-row { font-size: 18px; padding-top: 12px; }
    hr { border: none; border-top: 1px solid #e0e0e0; margin: 8px 0; }
    .info-text { color: #757575; font-size: 14px; margin-bottom: 20px; line-height: 1.7; }
    .full-width { width: 100%; justify-content: center; }
    .empty { text-align: center; padding: 60px; }
  `]
})
export class CheckoutComponent implements OnInit {
  items: CartItem[] = [];
  processing = false;
  error = '';
  success = '';

  constructor(
    public cartService: CartService,
    private orderService: OrderService,
    private authService: AuthService,
    private router: Router
  ) {}

  ngOnInit(): void {
    this.items = this.cartService.cartItems;
  }

  placeOrders(): void {
    this.processing = true;
    this.error = '';
    this.success = '';

    const email = this.authService.email || 'guest@ecomstore.com';

    // Place one order per cart item (each maps to a separate product order)
    const orderRequests = this.items.map(item =>
      this.orderService.placeOrder(item.product.id, item.quantity, email)
    );

    forkJoin(orderRequests).subscribe({
      next: () => {
        this.processing = false;
        this.success = 'All orders placed successfully! Redirecting to your orders...';
        this.cartService.clearCart();
        setTimeout(() => this.router.navigate(['/orders']), 2000);
      },
      error: err => {
        this.processing = false;
        this.error = err.error?.message || 'Order placement failed. Please try again.';
      }
    });
  }
}
