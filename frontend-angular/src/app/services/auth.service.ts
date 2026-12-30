import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { NguoiDung } from '../models/nguoi-dung';
import { API_BASE_URL } from './api.config';

export interface KetQuaDangNhap {
  user: NguoiDung;
  accessToken: string;
  expiresIn: number;
}

interface PhienDangNhap {
  user: NguoiDung;
  accessToken: string;
  hetHanLuc: number;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private api = `${API_BASE_URL}/TaiKhoan`;
  private readonly key = 'phienDangNhapNhaHang';
  private readonly keyCu = 'nguoiDungNhaHang';

  constructor(private http: HttpClient) {}

  dangKy(dto: any): Observable<any> {
    return this.http.post<any>(`${this.api}/dang-ky`, dto);
  }

  dangNhap(dto: any): Observable<KetQuaDangNhap> {
    return this.http.post<KetQuaDangNhap>(`${this.api}/dang-nhap`, dto);
  }

  dangNhapGoogle(idToken: string): Observable<KetQuaDangNhap> {
    return this.http.post<KetQuaDangNhap>(`${this.api}/dang-nhap-google`, { idToken });
  }

  layCauHinhGoogle(origin: string): Observable<{ clientId: string | null }> {
    return this.http.get<{ clientId: string | null }>(`${this.api}/google-config`, { params: { origin } });
  }

  luuDangNhap(ketQua: KetQuaDangNhap): boolean {
    if (!ketQua?.user?.id || typeof ketQua.accessToken !== 'string' || !ketQua.accessToken ||
      !Number.isFinite(ketQua.expiresIn) || ketQua.expiresIn <= 0) return false;

    const phien: PhienDangNhap = {
      user: ketQua.user,
      accessToken: ketQua.accessToken,
      hetHanLuc: Date.now() + ketQua.expiresIn * 1000
    };
    localStorage.setItem(this.key, JSON.stringify(phien));
    localStorage.removeItem(this.keyCu);
    return true;
  }

  private layPhien(): PhienDangNhap | null {
    const duLieu = localStorage.getItem(this.key);
    if (!duLieu) return null;

    try {
      const phien = JSON.parse(duLieu) as PhienDangNhap | null;
      if (phien?.user?.id && typeof phien.accessToken === 'string' && phien.accessToken &&
        Number.isFinite(phien.hetHanLuc) && phien.hetHanLuc > Date.now()) return phien;
    } catch {
      // Dữ liệu lưu trong trình duyệt không hợp lệ.
    }

    this.dangXuat();
    return null;
  }

  layNguoiDung(): NguoiDung | null {
    return this.layPhien()?.user ?? null;
  }

  daDangNhap(): boolean {
    return this.layNguoiDung() !== null;
  }

  dangXuat() {
    localStorage.removeItem(this.key);
    localStorage.removeItem(this.keyCu);
  }

  laAdmin(): boolean {
    const u = this.layNguoiDung();
    return u ? ['Admin', 'QuanLy'].includes(u.vaiTro) : false;
  }

  laQuanLy(): boolean {
    return this.laAdmin();
  }

  laStaff(): boolean {
    const u = this.layNguoiDung();
    return u ? ['Staff', 'NhanVien', 'Admin', 'QuanLy'].includes(u.vaiTro) : false;
  }

  laStaffOnly(): boolean {
    const u = this.layNguoiDung();
    return u ? ['Staff', 'NhanVien'].includes(u.vaiTro) : false;
  }

  laNhanVien(): boolean {
    return this.laStaff();
  }

  laCustomer(): boolean {
    const u = this.layNguoiDung();
    return u ? ['Customer', 'KhachHang'].includes(u.vaiTro) : false;
  }

  layHeaders(): { [key: string]: string } {
    const phien = this.layPhien();
    return phien ? { Authorization: `Bearer ${phien.accessToken}` } : {};
  }

  // Quản lý tài khoản (Admin)
  layTatCaTaiKhoan(): Observable<any[]> {
    return this.http.get<any[]>(this.api, { headers: this.layHeaders() });
  }

  taoTaiKhoan(dto: any): Observable<any> {
    return this.http.post<any>(this.api, dto, { headers: this.layHeaders() });
  }

  capNhatTaiKhoan(id: number, dto: any): Observable<any> {
    return this.http.put<any>(`${this.api}/${id}`, dto, { headers: this.layHeaders() });
  }

  doiTrangThaiTaiKhoan(id: number, trangThai: string): Observable<any> {
    return this.http.patch<any>(`${this.api}/${id}/trang-thai`, { trangThai }, { headers: this.layHeaders() });
  }

  capNhatThongTinCaNhan(id: number, dto: any): Observable<any> {
    return this.http.put<any>(`${this.api}/${id}/thong-tin`, dto, { headers: this.layHeaders() });
  }
}
