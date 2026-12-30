import { Component, OnInit, OnDestroy, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Observable, Subscription, timer } from 'rxjs';
import { DatbanService } from '../../services/datban.service';
import { AuthService } from '../../services/auth.service';
import { ThanhtoanService } from '../../services/thanhtoan.service';
import { dinhDangTienVND, layAnhBanLocal, layMaBan, tenKhuVucChuan } from '../../services/ban-hinh-anh.helper';

@Component({
  selector: 'app-lich-su-dat-ban',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './lich-su-dat-ban.html',
  styleUrls: ['./lich-su-dat-ban.css']
})
export class LichSuDatBanComponent implements OnInit, OnDestroy {
  dsDon: any[] = [];
  dangTai = true;
  thongBaoLoi = '';
  tabHienTai: 'tatca' | 'hoatdong' | 'dahuy' = 'tatca';
  thongTinQR: any = null;
  daHetHanCoc$?: Observable<boolean>;
  dangBaoDaChuyenCoc = false;
  hienQR = false;
  chiTietDon: any = null;
  hienChiTiet = false;
  private yeuCauDanhSach?: Subscription;
  private henTaiLai?: Subscription;
  private yeuCauQR?: Subscription;
  private maDatBanDangMoQR: string | null = null;

  constructor(
    private datbanService: DatbanService,
    private thanhtoanService: ThanhtoanService,
    public auth: AuthService,
    private cdr: ChangeDetectorRef
  ) { }

  xemLaiQR(don: any) {
    if (don.trangThai === 'DaHuy' || don.trangThaiCoc !== 'ChuaThanhToan') return;
    this.yeuCauQR?.unsubscribe();
    this.maDatBanDangMoQR = don.maDatBan;
    this.yeuCauQR = this.thanhtoanService.taoMaQR(don.maDatBan).subscribe({
      next: (r: any) => {
        // Nếu trong lúc chờ API QR, danh sách đã cập nhật đơn sang trạng thái không còn chờ cọc thì không mở popup cũ.
        const donMoiNhat = this.dsDon.find(d => d.maDatBan === don.maDatBan);
        if (this.maDatBanDangMoQR !== don.maDatBan ||
          (donMoiNhat && (donMoiNhat.trangThai === 'DaHuy' || donMoiNhat.trangThaiCoc !== 'ChuaThanhToan'))) {
          this.maDatBanDangMoQR = null;
          return;
        }
        this.thongTinQR = r;
        this.daHetHanCoc$ = this.thanhtoanService.theoDoiHanCoc(r.hanCocLuc);
        this.hienQR = true;
        this.cdr.detectChanges();
      },
      error: (err: any) => {
        this.maDatBanDangMoQR = null;
        alert(err.error?.thongBao || 'Không thể tạo mã QR!');
        this.taiDuLieu(true);
      }
    });
  }

  baoDaChuyenCoc() {
    if (this.dangBaoDaChuyenCoc || this.thongTinQR?.cheDoTest || !this.thongTinQR?.maDatBan) return;

    const maDatBan = this.thongTinQR.maDatBan;
    this.dangBaoDaChuyenCoc = true;
    this.thanhtoanService.baoDaChuyenCoc(maDatBan).subscribe({
      next: res => {
        this.dangBaoDaChuyenCoc = false;
        this.hienQR = false;
        this.maDatBanDangMoQR = null;
        // Cập nhật cục bộ ngay sang ChoDoiSoat để nếu lần tải lại gặp lỗi mạng vẫn giữ lịch tự thử lại.
        const don = this.dsDon.find(d => d.maDatBan === maDatBan);
        if (don && don.trangThai !== 'DaHuy') {
          don.trangThaiCoc = 'ChoDoiSoat';
          don.conLaiCocMs = null;
        }
        alert(res.thongBao);
        this.taiDuLieu(true);
      },
      error: err => {
        this.dangBaoDaChuyenCoc = false;
        alert(err.error?.thongBao || 'Chưa gửi được thông báo chuyển cọc. Vui lòng thử lại!');
        if (err.status === 409) this.taiDuLieu(true);
        this.cdr.detectChanges();
      }
    });
  }

  dongMaQR() {
    if (!this.dangBaoDaChuyenCoc) {
      this.yeuCauQR?.unsubscribe();
      this.maDatBanDangMoQR = null;
      this.hienQR = false;
    }
  }

  get soDonHoatDong(): number {
    return this.dsDon.filter(d => d.trangThai !== 'DaHuy').length;
  }

  get soDonDaHuy(): number {
    return this.dsDon.filter(d => d.trangThai === 'DaHuy').length;
  }

  get dsDonHienThi(): any[] {
    if (this.tabHienTai === 'hoatdong') return this.dsDon.filter(d => d.trangThai !== 'DaHuy');
    if (this.tabHienTai === 'dahuy') return this.dsDon.filter(d => d.trangThai === 'DaHuy');
    return this.dsDon;
  }

  ngOnInit(): void {
    this.taiDuLieu();
  }

  ngOnDestroy(): void {
    this.yeuCauDanhSach?.unsubscribe();
    this.henTaiLai?.unsubscribe();
    this.yeuCauQR?.unsubscribe();
  }

  taiDuLieu(tuDong = false) {
    this.henTaiLai?.unsubscribe();
    this.yeuCauDanhSach?.unsubscribe();
    const user = this.auth.layNguoiDung();
    if (!user) {
      this.dangTai = false;
      return;
    }
    if (!tuDong || this.dsDon.length === 0) this.dangTai = true;
    this.thongBaoLoi = '';
    this.yeuCauDanhSach = this.datbanService.layTheoTaiKhoan(user.id).subscribe({
      next: ds => {
        this.dsDon = Array.isArray(ds) ? ds : [];
        this.dangTai = false;
        const mocGanNhat = this.dsDon.reduce((moc, don) => Math.min(moc,
          don.conLaiCocMs ?? Infinity, don.conLaiHuyMs ?? Infinity), Infinity);
        const dangDoiSoat = this.dsDon.some(don => don.trangThai !== 'DaHuy' && don.trangThaiCoc === 'ChoDoiSoat');
        const choMs = Math.min(mocGanNhat, dangDoiSoat ? 15000 : Infinity);
        if (Number.isFinite(choMs)) this.datLichTaiLai(Math.max(250, Math.min(choMs, 86400000)));

        if (this.hienChiTiet && this.chiTietDon) {
          const moi = this.dsDon.find(d => d.id === this.chiTietDon.id);
          if (moi) this.chiTietDon = { ...this.chiTietDon, trangThai: moi.trangThai, trangThaiCoc: moi.trangThaiCoc };
        }
        const maQrHienTai = this.maDatBanDangMoQR || this.thongTinQR?.maDatBan;
        if (maQrHienTai && this.dsDon.some(d => d.maDatBan === maQrHienTai &&
          (d.trangThai === 'DaHuy' || d.trangThaiCoc !== 'ChuaThanhToan'))) {
          this.yeuCauQR?.unsubscribe();
          this.maDatBanDangMoQR = null;
          this.hienQR = false;
        }

        this.cdr.detectChanges();
      },
      error: err => {
        this.dangTai = false;
        if (this.dsDon.length === 0) {
          this.thongBaoLoi = 'Chưa thể kết nối để lấy danh sách đặt bàn.';
        }
        const canTheoDoiTiep = this.dsDon.some(d =>
          Number.isFinite(d.conLaiCocMs) || (d.trangThai !== 'DaHuy' && d.trangThaiCoc === 'ChoDoiSoat'));
        if ((tuDong || canTheoDoiTiep) && err.status !== 401 && err.status !== 403) {
          this.datLichTaiLai(5000);
        }
        this.cdr.detectChanges();
      }
    });
  }

  private datLichTaiLai(choMs: number) {
    this.henTaiLai = timer(choMs).subscribe(() => this.taiDuLieu(true));
  }

  xemChiTiet(don: any) {
    this.datbanService.layChiTiet(don.id).subscribe({
      next: (data: any) => {
        this.chiTietDon = data;
        this.hienChiTiet = true;
        this.cdr.detectChanges();
      },
      error: (err: any) => alert(err.error?.thongBao || 'Không thể tải chi tiết đơn đặt bàn!')
    });
  }

  dongChiTiet() {
    this.hienChiTiet = false;
    this.chiTietDon = null;
  }

  huyDon(id: number) {
    if (!confirm('Bạn có chắc chắn muốn hủy đơn đặt bàn này không?')) return;
    this.datbanService.capNhatTrangThai(id, 'DaHuy').subscribe({
      next: () => {
        alert('Đã hủy đặt bàn thành công!');
        this.taiDuLieu();
      },
      error: (err: any) => {
        alert(err.error?.thongBao || 'Hủy đặt bàn thất bại! Vui lòng thử lại.');
        this.taiDuLieu();
      }
    });
  }

  mauTrangThai(tt: string): string {
    const map: any = { ChoDuyet: 'badge-cho', DaXacNhan: 'badge-xacnhan', DangAn: 'badge-dangphucvu', HoanThanh: 'badge-hoan', DaHuy: 'badge-huy' };
    return map[tt] || 'badge-cho';
  }

  tenTrangThai(tt: string): string {
    const map: any = { ChoDuyet: 'Chờ duyệt', DaXacNhan: 'Đã xác nhận', DangAn: 'Đang phục vụ', HoanThanh: 'Hoàn thành', DaHuy: 'Đã hủy' };
    return map[tt] || tt;
  }

  formatGia(g: number): string {
    return dinhDangTienVND(g);
  }

  anhBanDon(don: any): string {
    return layAnhBanLocal({
      id: don?.banAnId,
      hinh: don?.hinhBan,
      loai: don?.loaiBan,
      sucChua: don?.sucChua || don?.soNguoi,
      tenBan: don?.tenBan
    });
  }

  maBanDon(don: any): string {
    return layMaBan({ id: don?.banAnId, tenBan: don?.tenBan });
  }

  dinhDangNgayGio(val: any): string {
    if (!val) return '';
    if (typeof val === 'string' && val.includes('/') && val.includes(':')) {
      return val;
    }
    const d = new Date(val);
    if (isNaN(d.getTime())) return String(val);
    const dd = String(d.getDate()).padStart(2, '0');
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const yyyy = d.getFullYear();
    const hh = String(d.getHours()).padStart(2, '0');
    const min = String(d.getMinutes()).padStart(2, '0');
    return `${dd}/${mm}/${yyyy} ${hh}:${min}`;
  }

  tenLoaiBan(loai: string): string {
    return tenKhuVucChuan(loai);
  }

  tenTrangThaiCoc(tt: string): string {
    const map: any = { DaThanhToan: 'Đã thanh toán', KhongCanCoc: 'Không cần cọc', ChuaThanhToan: 'Chưa thanh toán',
      ChoDoiSoat: 'Chờ đối soát', HetHan: 'Hết hạn cọc' };
    return map[tt] || tt || 'Chưa thanh toán';
  }

  // Xuất file Excel (.xlsx) chuẩn OpenXML: Mở trực tiếp trên Microsoft Excel xem được luôn, không cảnh báo, không lỗi font
  async xuatExcel() {
    const duLieu = this.dsDonHienThi;
    if (!duLieu || duLieu.length === 0) {
      alert('Không có đơn đặt bàn nào trong danh sách đang chọn để xuất file!');
      return;
    }

    const XLSX = await import('xlsx').catch(() => null);
    if (!XLSX) {
      alert('Chưa tải được chức năng xuất Excel. Vui lòng thử lại.');
      return;
    }

    const d = new Date();
    const nam = d.getFullYear();
    const thang = String(d.getMonth() + 1).padStart(2, '0');
    const ngay = String(d.getDate()).padStart(2, '0');
    const gio = String(d.getHours()).padStart(2, '0');
    const phut = String(d.getMinutes()).padStart(2, '0');

    const headers = [
      'STT',
      'Mã Đặt Bàn',
      'Bàn Ăn',
      'Loại Bàn',
      'Thời Gian Đến',
      'Số Lượng Khách',
      'Tiền Cọc (VNĐ)',
      'Trạng Thái Cọc',
      'Trạng Thái Đơn',
      'Ghi Chú'
    ];

    const rows = duLieu.map((don, idx) => [
      idx + 1,
      don.maDatBan || '',
      don.tenBan || ('Bàn #' + don.banAnId),
      this.tenLoaiBan(don.loaiBan),
      don.ngayDen || '',
      don.soNguoi || 1,
      don.tienCoc || 0,
      don.cheDoVietQrDemo ? `VietQR demo · ${this.tenTrangThaiCoc(don.trangThaiCoc)}` : this.tenTrangThaiCoc(don.trangThaiCoc),
      this.tenTrangThai(don.trangThai),
      don.ghiChu || ''
    ]);

    const aoa = [headers, ...rows];
    const ws = XLSX.utils.aoa_to_sheet(aoa);

    // Căn độ rộng cột rộng rãi để không bị lỗi ###### ở cột thời gian
    ws['!cols'] = [
      { wch: 6 },   // STT
      { wch: 20 },  // Mã Đặt Bàn
      { wch: 28 },  // Bàn Ăn
      { wch: 16 },  // Loại Bàn
      { wch: 22 },  // Thời Gian Đến
      { wch: 16 },  // Số Lượng Khách
      { wch: 18 },  // Tiền Cọc
      { wch: 18 },  // Trạng Thái Cọc
      { wch: 18 },  // Trạng Thái Đơn
      { wch: 32 }   // Ghi Chú
    ];

    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, 'Lịch Sử Đặt Bàn');
    XLSX.writeFile(wb, `LichSuDatBan_${nam}${thang}${ngay}_${gio}${phut}.xlsx`);
  }
}
