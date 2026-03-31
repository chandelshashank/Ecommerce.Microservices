import { Component, OnInit } from '@angular/core';
import { ProductService } from '@core/services/product.service';
import { CartService } from '@core/services/cart.service';
import { Product } from '@core/models';

@Component({
  selector: 'app-product-list',
  template: `
    <div class="page-header">
      <h1>Browse Products</h1>
      <p>Discover our latest collection</p>
    </div>

    <div *ngIf="loading" class="spinner"></div>

    <div *ngIf="!loading" class="product-grid">
      <div *ngFor="let product of products" class="card product-card">
        <div class="product-image">
          <span class="material-icons">inventory_2</span>
        </div>
        <div class="product-info">
          <h3>
            <a [routerLink]="['/products', product.id]">{{ product.name }}</a>
          </h3>
          <p class="description">{{ product.description }}</p>
          <div class="product-footer">
            <span class="price">₹{{ product.price | number:'1.2-2' }}</span>
            <span [class]="product.stockQuantity > 0 ? 'badge badge-success' : 'badge badge-error'">
              {{ product.stockQuantity > 0 ? 'In Stock' : 'Out of Stock' }}
            </span>
          </div>
          <button class="btn btn-accent full-width"
                  [disabled]="product.stockQuantity === 0"
                  (click)="addToCart(product)">
            <span class="material-icons" style="font-size:18px">add_shopping_cart</span>
            Add to Cart
          </button>
        </div>
      </div>
    </div>

    <p *ngIf="!loading && products.length === 0" style="text-align:center; color:#757575; padding:40px;">
      No products available at the moment.
    </p>
  `,
  styles: [`
    .page-header { margin-bottom: 24px; }
    .page-header h1 { font-size: 28px; }
    .page-header p { color: #757575; }
    .product-card { display: flex; flex-direction: column; }
    .product-image {
      background: linear-gradient(135deg, #e3f2fd, #bbdefb); display: flex;
      align-items: center; justify-content: center; height: 180px;
    }
    .product-image .material-icons { font-size: 64px; color: #1976d2; opacity: .4; }
    .product-info { padding: 16px; flex: 1; display: flex; flex-direction: column; gap: 8px; }
    .product-info h3 a { color: #212121; text-decoration: none; }
    .product-info h3 a:hover { color: #1976d2; }
    .description { color: #757575; font-size: 14px; flex: 1; }
    .product-footer { display: flex; justify-content: space-between; align-items: center; }
    .price { font-size: 22px; font-weight: 700; color: #1976d2; }
    .full-width { width: 100%; justify-content: center; }
  `]
})
export class ProductListComponent implements OnInit {
  products: Product[] = [];
  loading = true;

  constructor(private productService: ProductService, private cartService: CartService) {}

  ngOnInit(): void {
    this.productService.getAll().subscribe({
      next: products => { this.products = products; this.loading = false; },
      error: () => { this.loading = false; }
    });
  }

  addToCart(product: Product): void {
    this.cartService.addToCart(product);
  }
}
