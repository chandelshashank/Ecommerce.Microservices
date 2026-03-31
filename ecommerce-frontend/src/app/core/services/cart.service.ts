import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable } from 'rxjs';
import { CartItem, Product } from '../models';

@Injectable({ providedIn: 'root' })
export class CartService {
  private items$ = new BehaviorSubject<CartItem[]>(this.loadCart());

  get cartItems$(): Observable<CartItem[]> {
    return this.items$.asObservable();
  }

  get cartItems(): CartItem[] {
    return this.items$.value;
  }

  get totalAmount(): number {
    return this.items$.value.reduce((sum, item) => sum + item.product.price * item.quantity, 0);
  }

  get itemCount(): number {
    return this.items$.value.reduce((sum, item) => sum + item.quantity, 0);
  }

  addToCart(product: Product, quantity: number = 1): void {
    const items = [...this.items$.value];
    const existing = items.find(i => i.product.id === product.id);

    if (existing) {
      existing.quantity += quantity;
    } else {
      items.push({ product, quantity });
    }

    this.updateCart(items);
  }

  removeFromCart(productId: string): void {
    const items = this.items$.value.filter(i => i.product.id !== productId);
    this.updateCart(items);
  }

  updateQuantity(productId: string, quantity: number): void {
    const items = [...this.items$.value];
    const item = items.find(i => i.product.id === productId);
    if (item) {
      item.quantity = Math.max(1, quantity);
      this.updateCart(items);
    }
  }

  clearCart(): void {
    this.updateCart([]);
  }

  private updateCart(items: CartItem[]): void {
    this.items$.next(items);
    localStorage.setItem('ecommerce_cart', JSON.stringify(items));
  }

  private loadCart(): CartItem[] {
    const stored = localStorage.getItem('ecommerce_cart');
    return stored ? JSON.parse(stored) : [];
  }
}
