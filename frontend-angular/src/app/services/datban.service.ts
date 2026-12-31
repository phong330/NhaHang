import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AuthService } from './auth.service';
import { API_BASE_URL } from './api.config';

export interface TamTinhDatBan {
  tienCoc: number;
  tienCocChuan: number;
  tongTienMon: number;
  phuongThucThanhToan?: 'taiquan' | 'qr';
  batBuocCoc?: boolean;
  lyDoBatBuocCoc?: string | null;
  cheDoVietQrDemo: boolean;
  soPhutGiuBan: number;
  chiTietMon: { monAnId: number; soLuong: number; donGia: number }[];
}

export interface DonDaLuu {
  donId: number;
  maDatBan: string;
  tienCoc: number;
  cheDoVietQrDemo: boolean;
  trangThai: string;
  trangThaiCoc: string;
}

@Injectable({ providedIn: 'root' })
export class DatbanService {
  private api = `${API_BASE_URL}/DonDatBan`;
  constructor(private http: HttpClient, private auth: AuthService) {}

  layTatCa(ngay?: string): Observable<any[]> {
    const url = ngay ? `${this.api}?ngay=${ngay}` : this.api;
    return this.http.get<any[]>(url, { headers: this.auth.layHeaders() });
  }

  layTheoTaiKhoan(taiKhoanId: number): Observable<any[]> {
    return this.http.get<any[]>(`${this.api}/tai-khoan/${taiKhoanId}`, { headers: this.auth.layHeaders() });
  }

  layChiTiet(id: number): Observable<any> {
    return this.http.get<any>(`${this.api}/${id}/chi-tiet`, { headers: this.auth.layHeaders() });
  }

  taoDon(dto: any): Observable<DonDaLuu> {
    return this.http.post<DonDaLuu>(this.api, dto, { headers: this.auth.layHeaders() });
  }

  layYeuCau(khoa: string): Observable<DonDaLuu> {
    return this.http.get<DonDaLuu>(`${this.api}/yeu-cau/${khoa}`, { headers: this.auth.layHeaders() });
  }

  huyYeuCau(khoa: string): Observable<{ thongBao: string }> {
    return this.http.post<{ thongBao: string }>(`${this.api}/yeu-cau/${khoa}/huy`, {}, { headers: this.auth.layHeaders() });
  }

  tinhTamTinh(dto: any): Observable<TamTinhDatBan> { return this.http.post<TamTinhDatBan>(`${this.api}/tinh-tam-tinh`, dto, { headers: this.auth.layHeaders() }); }

  capNhatTrangThai(id: number, trangThai: string, trangThaiCoc?: string): Observable<any> {
    return this.http.put(`${this.api}/${id}/trang-thai`, { trangThai, trangThaiCoc }, { headers: this.auth.layHeaders() });
  }

  phanLoaiCoc(id: number, demo: boolean): Observable<{ thongBao: string }> {
    return this.http.put<{ thongBao: string }>(`${this.api}/${id}/phan-loai-coc`, { demo }, { headers: this.auth.layHeaders() });
  }

  layThongKe(): Observable<any> { return this.http.get(`${this.api}/thong-ke`, { headers: this.auth.layHeaders() }); }
  layDoanhThuThang(): Observable<any[]> { return this.http.get<any[]>(`${this.api}/doanh-thu-thang`, { headers: this.auth.layHeaders() }); }
}
