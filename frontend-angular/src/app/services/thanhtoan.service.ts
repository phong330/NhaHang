import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AuthService } from './auth.service';
import { API_BASE_URL } from './api.config';

@Injectable({ providedIn: 'root' })
export class ThanhtoanService {
  private api = `${API_BASE_URL}/ThanhToan`;
  constructor(private http: HttpClient, private auth: AuthService) {}

  taoVnPay(maDatBan: string, soTien: number): Observable<any> {
    return this.http.post<any>(`${this.api}/tao-thanh-toan-vnpay`, { maDatBan, soTien });
  }

  taoMaQR(maDatBan: string, soTien: number): Observable<any> {
    return this.http.post<any>(`${this.api}/tao-ma-qr`, { maDatBan, soTien }, { headers: this.auth.layHeaders() });
  }

  xacNhanCoc(id: number): Observable<any> {
    return this.http.post<any>(`${this.api}/xac-nhan-coc/${id}`, {}, { headers: this.auth.layHeaders() });
  }
}
