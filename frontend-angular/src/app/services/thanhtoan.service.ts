import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { catchError, EMPTY, map, Observable, of, startWith, throwError, timer } from 'rxjs';
import { AuthService } from './auth.service';
import { API_BASE_URL } from './api.config';

@Injectable({ providedIn: 'root' })
export class ThanhtoanService {
  private api = `${API_BASE_URL}/ThanhToan`;
  constructor(private http: HttpClient, private auth: AuthService) {}

  taoVnPay(maDatBan: string, soTien: number): Observable<any> {
    return this.http.post<any>(`${this.api}/tao-thanh-toan-vnpay`, { maDatBan, soTien }, { headers: this.auth.layHeaders() });
  }

  layKetQuaVnPay(maDatBan: string): Observable<{ daXacNhanCoc: boolean }> {
    return this.http.get<{ daXacNhanCoc: boolean }>(`${this.api}/vnpay-ket-qua`, {
      params: { maDatBan }, headers: this.auth.layHeaders()
    });
  }

  taoMaQR(maDatBan: string): Observable<any> {
    return this.http.post<any>(`${this.api}/tao-ma-qr`, { maDatBan }, { headers: this.auth.layHeaders() });
  }

  baoDaChuyenCoc(maDatBan: string): Observable<{ thongBao: string }> {
    return this.http.post<{ thongBao: string }>(`${this.api}/bao-da-chuyen-coc`, { maDatBan }, { headers: this.auth.layHeaders() });
  }

  theoDoiHanCoc(hanCocLuc?: string | null): Observable<boolean> {
    if (!hanCocLuc) return of(false);

    const thoiGianConLai = Date.parse(hanCocLuc) - Date.now();
    return thoiGianConLai > 0
      ? timer(thoiGianConLai).pipe(map(() => true), startWith(false))
      : of(true);
  }

  xacNhanCoc(id: number): Observable<any> {
    const url = `${this.api}/xac-nhan-coc/${id}`;
    return this.http.post<any>(url, {}, { headers: this.auth.layHeaders() }).pipe(
      catchError(err => {
        if (err.error?.maLoi !== 'can-gio-chuyen-khoan') return throwError(() => err);

        const gioChuyen = window.prompt('Nhập giờ chuyển khoản trên sao kê theo giờ Việt Nam (YYYY-MM-DD HH:mm:ss).');
        if (gioChuyen === null) return EMPTY;

        const gio = gioChuyen.trim();
        if (!/^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$/.test(gio)) {
          return throwError(() => ({ error: { thongBao: 'Giờ chuyển khoản phải có định dạng YYYY-MM-DD HH:mm:ss.' } }));
        }

        const gioChuyenKhoan = `${gio.replace(' ', 'T')}+07:00`;
        return this.http.post<any>(url, { gioChuyenKhoan }, { headers: this.auth.layHeaders() });
      })
    );
  }
}
