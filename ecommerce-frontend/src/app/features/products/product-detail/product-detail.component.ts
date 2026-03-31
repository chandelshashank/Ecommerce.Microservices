import { Component, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { ProductService } from '@core/services/product.service';
import { CartService } from '@core/services/cart.service';
import { Product } from '@core/models';

@Component({
  selector: 'app-product-detail',
  template: `
    <div *ngIf="loading" class="spinner"></div>

    <div *ngIf="!loading && product" class="detail-layout">
      <div class="card detail-image">
        <span class="material-icons">inventory_2</span>
      </div>

      <div class="detail-info">
        <h1>{{ product.name }}</h1>
        <span [class]="product.stockQuantity > 0 ? 'badge badge-success' : 'badge badge-error'">
          {{ product.stockQuantity > 0 ? product.stockQuantity + ' in stock' : 'Out of Stock' }}
        </span>
        <p class="price">₹{{ product.price | number:'1.2-2' }}</p>
        <p class="description">{{ product.description }}</p>

        <div class="qty-row">
          <label>Quantity:</label>
          <button class="btn btn-outline" (click)="qty = qty > 1 ? qty - 1 : 1">−</button>
          <span class="qty-value">{{ qty }}</span>
          <button class="btn btn-outline" (click)="qty = qty + 1">+</button>
        </div>

        <button class="btn btn-accent"
                [disabled]="product.stockQuantity === 0"
                (click)="addToCart()">
          <span class="material-icons" style="font-size:18px">add_shopping_cart</span>
          Add to Cart
        </button>
        <p *ngIf="added" class="success-text" style="margin-top:8px">✓ Added to cart!</p>

        <a routerLink="/products" style="display:inline-block; margin-top:16px;">← Back to products</a>
      </div>
    </div>

    <p *ngIf="!loading && !product" style="text-align:center; padding:40px;">Product not found.</p>
  `,
  styles: [`
    .detail-layout { display: grid; grid-template-columns: 1fr 1fr; gap: 32px; }
    .detail-image {
      background: linear-gradient(135deg, #e3f2fd, #bbdefb); display: flex;
      align-items: center; justify-content: center; min-height: 400px;
    }
    .detail-image .material-icons { font-size: 120px; color: #1976d2; opacity: .3; }
    .detail-info { display: flex; flex-direction: column; gap: 12px; }
    .detail-info h1 { font-size: 32px; }
    .price { font-size: 28px; font-weight: 700; color: #1976d2; }
    .description { color: #616161; line-height: 1.8; }
    .qty-row { display: flex; align-items: center; gap: 12px; }
    .qty-value { font-size: 18px; font-weight: 600; min-width: 30px; text-align: center; }
  `]
})
export class ProductDetailComponent implements OnInit {
  product: Product | null = null;
  loading = true;
  qty = 1;
  added = false;

  constructor(
    private route: ActivatedRoute,
    private productService: ProductService,
    private cartService: CartService
  ) {}

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.productService.getById(id).subscribe({
        next: p => { this.product = p; this.loading = false; },
        error: () => { this.loading = false; }
      });
    }
  }

  addToCart(): void {
    if (this.product) {
      this.cartService.addToCart(this.product, this.qty);
      this.added = true;
      setTimeout(() => this.added = false, 2000);
    }
  }
}
