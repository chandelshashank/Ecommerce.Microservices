import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '@env/environment';
import { ApiResponse, Order } from '../models';

@Injectable({ providedIn: 'root' })
export class OrderService {

  constructor(private http: HttpClient) {}

  placeOrder(productId: string, quantity: number, customerEmail: string): Observable<Order | null> {
    return this.http.post<ApiResponse<Order>>(`${environment.apiUrl}/orders`, {
      productId, quantity, customerEmail
    }).pipe(map(res => res.data));
  }

  getAll(): Observable<Order[]> {
    return this.http.get<ApiResponse<Order[]>>(`${environment.apiUrl}/orders`)
      .pipe(map(res => res.data ?? []));
  }

  getById(id: string): Observable<Order | null> {
    return this.http.get<ApiResponse<Order>>(`${environment.apiUrl}/orders/${id}`)
      .pipe(map(res => res.data));
  }
}
