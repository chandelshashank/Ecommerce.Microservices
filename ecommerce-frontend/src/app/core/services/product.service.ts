import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '@env/environment';
import { ApiResponse, Product } from '../models';

@Injectable({ providedIn: 'root' })
export class ProductService {

  constructor(private http: HttpClient) {}

  getAll(): Observable<Product[]> {
    return this.http.get<ApiResponse<Product[]>>(`${environment.apiUrl}/products`)
      .pipe(map(res => res.data ?? []));
  }

  getById(id: string): Observable<Product | null> {
    return this.http.get<ApiResponse<Product>>(`${environment.apiUrl}/products/${id}`)
      .pipe(map(res => res.data));
  }
}
