import { Component } from '@angular/core';
import { CartService } from '@core/services/cart.service';
import { CartItem } from '@core/models';

@Component({
  selector: 'app-cart',
  template: `
    <h1 style="margin-bottom: 24px;">Shopping Cart</h1>

    <div *ngIf="(cartService.cartItems$ | async) as items">
      <div *ngIf="items.length === 0" class="empty-cart">
        <span class="material-icons" style="font-size:64px; color:#bdbdbd;">shopping_cart</span>
        <p>Your cart is empty</p>
        <a routerLink="/products" class="btn btn-primary">Browse Products</a>
      </div>

      <div *ngIf="items.length > 0">
        <div class="card cart-table">
          <table>
            <thead>
              <tr>
                <th>Product</th>
                <th>Price</th>
                <th>Quantity</th>
                <th>Subtotal</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              <tr *ngFor="let item of items">
                <td>
                  <a [routerLink]="['/products', item.product.id]">{{ item.product.name }}</a>
                </td>
                <td>₹{{ item.product.price | number:'1.2-2' }}</td>
                <td>
                  <div class="qty-controls">
                    <button (click)="updateQty(item, -1)">−</button>
                    <span>{{ item.quantity }}</span>
                    <button (click)="updateQty(item, 1)">+</button>
                  </div>
                </td>
                <td class="subtotal">₹{{ item.product.price * item.quantity | number:'1.2-2' }}</td>
                <td>
                  <button class="btn-remove" (click)="cartService.removeFromCart(item.product.id)">
                    <span class="material-icons">delete</span>
                  </button>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

        <div class="cart-summary">
          <div class="total">
            Total: <strong>₹{{ cartService.totalAmount | number:'1.2-2' }}</strong>
          </div>
          <div class="actions">
            <button class="btn btn-outline" (click)="cartService.clearCart()">Clear Cart</button>
            <a routerLink="/checkout" class="btn btn-primary">
              <span class="material-icons" style="font-size:18px">payment</span>
              Proceed to Checkout
            </a>
          </div>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .empty-cart { text-align: center; padding: 60px 0; }
    .empty-cart p { color: #757575; margin: 12px 0 20px; font-size: 18px; }
    .cart-table { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; }
    th, td { padding: 14px 16px; text-align: left; border-bottom: 1px solid #e0e0e0; }
    th { font-size: 13px; color: #757575; text-transform: uppercase; }
    .subtotal { font-weight: 600; }
    .qty-controls { display: flex; align-items: center; gap: 8px; }
    .qty-controls button {
      width: 28px; height: 28px; border: 1px solid #e0e0e0; background: #fff;
      border-radius: 4px; cursor: pointer; font-size: 16px;
    }
    .qty-controls span { min-width: 24px; text-align: center; font-weight: 600; }
    .btn-remove {
      background: none; border: none; cursor: pointer; color: #c62828;
    }
    .cart-summary {
      display: flex; justify-content: space-between; align-items: center;
      margin-top: 20px; padding: 16px 0;
    }
    .total { font-size: 22px; }
    .actions { display: flex; gap: 12px; }
  `]
})
export class CartComponent {
  constructor(public cartService: CartService) {}

  updateQty(item: CartItem, delta: number): void {
    this.cartService.updateQuantity(item.product.id, item.quantity + delta);
  }
}
