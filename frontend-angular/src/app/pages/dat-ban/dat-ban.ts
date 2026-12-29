import { Component, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { BanService } from '../../services/ban.service';
import { MonanService } from '../../services/monan.service';
import { DatbanService } from '../../services/datban.service';
import { ThanhtoanService } from '../../services/thanhtoan.service';
import { AuthService } from '../../services/auth.service';
import { BanAn } from '../../models/ban-an';
import { MonAn } from '../../models/mon-an';
import { ANH_DU_PHONG_LOCAL, layAnhMonLocal } from '../../services/mon-an-hinh-anh.helper';
import {
  chuanHoaKhuVuc,
  dinhDangNgayVN,
  dinhDangTienVND,
  layAnhBanLocal,
  layMaBan,
  layTenBanHienThi,
  locVaSapXepBanDat,
  nhomBanTheoKhuVuc,
  NhomBanTheoKhuVuc,
  tenKhuVucChuan
} from '../../services/ban-hinh-anh.helper';

@Component({
  selector: 'app-dat-ban',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, FormsModule],
  templateUrl: './dat-ban.html',
  styleUrls: ['./dat-ban.css']
})
export class DatBanComponent {
  buoc = 1; // 1: Thời gian & Khách | 2: Chọn bàn | 3: Đặt món trước | 4: Xác nhận & Cọc

  formThongTin: FormGroup;
  dsBanTrong: BanAn[] = [];
  banDaChon: BanAn | null = null;
  dsMonAn: MonAn[] = [];
  monDaChon: { mon: MonAn; soLuong: number }[] = [];
  phuongThucThanhToan = 'taiquan'; // 'taiquan' | 'qr'

  // Bộ lọc bàn theo khu vực (đồng bộ không emoji)
  khuVucLoc = 'TatCa';
  cacKhuVuc = [
    { key: 'TatCa', ten: 'Tất cả khu vực' },
    { key: 'KhuA', ten: 'Khu vực A' },
    { key: 'KhuB', ten: 'Khu vực B' },
    { key: 'VIP', ten: 'Khu VIP' }
  ];

  // Bộ lọc món đặt trước (6 danh mục)
  danhMucMonDat = 'TatCa';
  tuKhoaMonDat = '';
  cacDanhMucMon = [
    { key: 'TatCa', ten: 'Tất cả' },
    { key: 'KhaiVi', ten: 'Khai vị' },
    { key: 'MonChinh', ten: 'Món chính' },
    { key: 'HaiSan', ten: 'Hải sản' },
    { key: 'MonChay', ten: 'Món chay' },
    { key: 'DoUong', ten: 'Đồ uống' },
    { key: 'TrangMieng', ten: 'Tráng miệng' }
  ];

  dangTai = false;
  thongBaoLoi = '';
  thongBaoBanThayDoi = '';
  private monIdTuThucDon: number | null = null;

  // QR payment info & báo giá từ Backend
  thongTinQR: any = null;
  hienQR = false;
  tamTinhServer: { tienCoc: number; tongTienMon: number; tienCocChuan: number } | null = null;
  dangTinhTamTinh = false;
  loiTamTinh = '';

  // Danh sách khung giờ phục vụ thực tế (10:00 - 22:00, lượt cuối 20:30)
  dsKhungGio = [
    { gio: '10:00', label: '10:00 (Ca trưa)' },
    { gio: '10:30', label: '10:30 (Ca trưa)' },
    { gio: '11:00', label: '11:00 (Ca trưa)' },
    { gio: '11:30', label: '11:30 (Ca trưa)' },
    { gio: '12:00', label: '12:00 (Ca trưa)' },
    { gio: '12:30', label: '12:30 (Ca trưa)' },
    { gio: '13:00', label: '13:00 (Ca trưa)' },
    { gio: '13:30', label: '13:30 (Ca trưa)' },
    { gio: '17:00', label: '17:00 (Ca tối)' },
    { gio: '17:30', label: '17:30 (Ca tối)' },
    { gio: '18:00', label: '18:00 (Ca tối)' },
    { gio: '18:30', label: '18:30 (Ca tối)' },
    { gio: '19:00', label: '19:00 (Ca tối)' },
    { gio: '19:30', label: '19:30 (Ca tối)' },
    { gio: '20:00', label: '20:00 (Ca tối)' },
    { gio: '20:30', label: '20:30 (Ca tối - Lượt cuối)' }
  ];

  constructor(
    private fb: FormBuilder,
    private route: ActivatedRoute,
    public router: Router,
    private banService: BanService,
    private monanService: MonanService,
    private datbanService: DatbanService,
    private thanhtoanService: ThanhtoanService,
    public auth: AuthService,
    private cdr: ChangeDetectorRef
  ) {
    const homNay = this.ngayHienTai();
    const daHetGioHomNay = this.hetGioChoNgay(homNay);

    const ngayKhoiTao = daHetGioHomNay ? this.ngayMai() : homNay;
    const gioKhoiTao = daHetGioHomNay ? '11:30' : this.layGioGoiYHopLe(ngayKhoiTao);

    this.formThongTin = this.fb.group({
      ngayDen: [ngayKhoiTao, [Validators.required, this.kiemTraNgayKhongQuaKhu()]],
      gioDen: [gioKhoiTao, Validators.required],
      soNguoi: [2, [Validators.required, Validators.min(1), Validators.max(20)]],
      ghiChu: ['']
    });

    // Tự động điều chỉnh giờ hợp lệ khi người dùng đổi ngày
    this.formThongTin.get('ngayDen')?.valueChanges.subscribe(ngay => {
      if (ngay === this.ngayHienTai() && this.hetGioChoNgay(ngay)) {
        this.thongBaoLoi = 'Hôm nay nhà hàng đã hết khung giờ nhận bàn (lượt cuối 20:30). Vui lòng chọn ngày mai trở đi.';
        this.formThongTin.patchValue({ gioDen: '' }, { emitEvent: false });
      } else {
        if (this.thongBaoLoi.includes('hết khung giờ nhận bàn') || this.thongBaoLoi.includes('hết giờ nhận bàn')) {
          this.thongBaoLoi = '';
        }
        const gioChon = this.formThongTin.get('gioDen')?.value;
        if (!gioChon || this.laGioDaQua(gioChon, ngay)) {
          this.formThongTin.patchValue({ gioDen: this.layGioGoiYHopLe(ngay) }, { emitEvent: false });
        }
      }
      this.cdr.detectChanges();
    });

    // Nhận query params từ Trang chủ / Thực đơn
    this.route.queryParams.subscribe(p => {
      const targetNgay = p['ngay'] && p['ngay'] >= homNay ? p['ngay'] : ngayKhoiTao;
      if (p['ngay']) {
        this.formThongTin.patchValue({ ngayDen: targetNgay });
      }
      if (p['gio']) {
        const gioHopLe = this.laGioDaQua(p['gio'], targetNgay)
          ? this.layGioGoiYHopLe(targetNgay)
          : p['gio'];
        this.formThongTin.patchValue({ gioDen: gioHopLe });
      }
      if (p['soNguoi']) this.formThongTin.patchValue({ soNguoi: +p['soNguoi'] });
      if (p['monId']) {
        this.monIdTuThucDon = +p['monId'];
        this.tuDongChonMonTuThucDon();
      }
      if (p['khuVuc'] && ['TatCa', 'KhuA', 'KhuB', 'VIP'].includes(p['khuVuc'])) {
        this.khuVucLoc = p['khuVuc'];
      }
    });

    // Tải danh sách món ăn đang phục vụ
    this.monanService.layTatCa().subscribe({
      next: ds => {
        this.dsMonAn = Array.isArray(ds) ? ds.filter(m => m.conHang) : [];
        this.tuDongChonMonTuThucDon();
        this.cdr.detectChanges();
      },
      error: () => { }
    });
  }

  private tuDongChonMonTuThucDon() {
    if (!this.monIdTuThucDon || this.dsMonAn.length === 0) return;
    const mon = this.dsMonAn.find(m => m.id === this.monIdTuThucDon);
    if (mon && !this.monDaChon.some(x => x.mon.id === mon.id)) {
      this.monDaChon.push({ mon, soLuong: 1 });
    }
    this.monIdTuThucDon = null;
  }

  kiemTraNgayKhongQuaKhu() {
    return (control: any) => {
      if (!control.value) return null;
      const homNay = this.ngayHienTai();
      return control.value < homNay ? { ngayQuaKhu: true } : null;
    };
  }

  laGioDaQua(gioStr: string, ngayStr?: string): boolean {
    const ngayChon = ngayStr ?? this.formThongTin?.get('ngayDen')?.value;
    if (!ngayChon) return false;
    const homNay = this.ngayHienTai();
    if (ngayChon > homNay) return false;
    if (ngayChon < homNay) return true;

    const [gio, phut] = (gioStr || '00:00').split(':').map(Number);
    const now = new Date();
    const phutChon = gio * 60 + phut;
    const phutHienTai = now.getHours() * 60 + now.getMinutes();
    return phutChon <= (phutHienTai + 15);
  }

  get dsKhungGioHopLe() {
    const ngayChon = this.formThongTin?.get('ngayDen')?.value || this.ngayHienTai();
    return this.dsKhungGio.filter(slot => !this.laGioDaQua(slot.gio, ngayChon));
  }

  hetGioChoNgay(ngayStr: string): boolean {
    return this.dsKhungGio.every(k => this.laGioDaQua(k.gio, ngayStr));
  }

  hetGioHomNay(): boolean {
    const ngayChon = this.formThongTin?.get('ngayDen')?.value;
    if (!ngayChon || ngayChon !== this.ngayHienTai()) return false;
    return this.hetGioChoNgay(ngayChon);
  }

  layGioGoiYHopLe(ngayStr?: string): string {
    const targetNgay = ngayStr ?? this.formThongTin?.get('ngayDen')?.value ?? this.ngayHienTai();
    const slot = this.dsKhungGio.find(k => !this.laGioDaQua(k.gio, targetNgay));
    return slot ? slot.gio : '';
  }

  get ngayDenHienThi(): string {
    return dinhDangNgayVN(this.formThongTin?.get('ngayDen')?.value);
  }

  get gioDenHienThi(): string {
    return this.formThongTin?.get('gioDen')?.value || '';
  }

  // BƯỚC 1 -> BƯỚC 2: Tìm bàn trống & kiểm tra lại tính hợp lệ của bàn đã chọn trước đó
  timBanTrong() {
    this.thongBaoLoi = '';
    this.thongBaoBanThayDoi = '';

    if (this.formThongTin.invalid) {
      this.formThongTin.markAllAsTouched();
      if (this.formThongTin.get('ngayDen')?.hasError('ngayQuaKhu')) {
        this.thongBaoLoi = 'Không được chọn ngày trong quá khứ. Vui lòng chọn từ hôm nay trở đi.';
      } else if (this.formThongTin.get('soNguoi')?.invalid) {
        this.thongBaoLoi = 'Vui lòng nhập số lượng khách hợp lệ (từ 1 đến 20 người).';
      } else {
        this.thongBaoLoi = 'Vui lòng chọn đầy đủ ngày, khung giờ và số lượng khách.';
      }
      this.cdr.detectChanges();
      return;
    }

    const { ngayDen, gioDen, soNguoi } = this.formThongTin.value;
    const homNay = this.ngayHienTai();

    if (ngayDen < homNay) {
      this.thongBaoLoi = 'Không được chọn ngày trong quá khứ. Vui lòng chọn từ hôm nay trở đi.';
      this.cdr.detectChanges();
      return;
    }

    if (this.hetGioHomNay() && ngayDen === homNay) {
      this.thongBaoLoi = 'Hôm nay đã hết khung giờ nhận bàn (lượt cuối 20:30). Vui lòng chọn ngày mai trở đi.';
      this.cdr.detectChanges();
      return;
    }

    if (!gioDen || this.laGioDaQua(gioDen, ngayDen)) {
      this.thongBaoLoi = 'Khung giờ đã chọn đã trôi qua. Vui lòng chọn khung giờ sắp tới hoặc ngày khác.';
      this.cdr.detectChanges();
      return;
    }

    const ngayGio = `${ngayDen}T${gioDen}:00`;
    const banTruocDoId = this.banDaChon?.id ?? null;
    const maBanTruocDo = this.banDaChon ? layMaBan(this.banDaChon) : '';

    this.dangTai = true;
    this.buoc = 2;
    this.cdr.detectChanges();

    this.banService.layBanTrong(ngayGio, soNguoi).subscribe({
      next: ds => {
        const danhSach = Array.isArray(ds) ? ds : [];
        this.dsBanTrong = locVaSapXepBanDat(danhSach, 'TatCa', Number(soNguoi) || 2);

        // Kiểm tra lại bàn đã chọn trước đó có còn hợp lệ cho ngày/giờ/số khách mới không
        if (banTruocDoId) {
          const vanHopLe = this.dsBanTrong.find(b => b.id === banTruocDoId) || null;
          if (vanHopLe) {
            this.banDaChon = vanHopLe;
          } else {
            this.banDaChon = null;
            this.thongBaoBanThayDoi = `Bàn ${maBanTruocDo} đã chọn trước đó không còn khả dụng cho khung giờ hoặc số khách mới. Vui lòng chọn bàn khác phù hợp.`;
          }
        }

        // Nếu khu vực đang lọc không còn bàn nào thì tự chuyển về Tất cả khu vực
        if (this.khuVucLoc !== 'TatCa' && this.demBanTheoKhuVuc(this.khuVucLoc) === 0) {
          this.khuVucLoc = 'TatCa';
        }

        this.dangTai = false;
        this.cdr.detectChanges();
      },
      error: (err) => {
        this.buoc = 1;
        this.thongBaoLoi = err.error?.thongBao || 'Không tải được danh sách bàn trống. Vui lòng thử lại.';
        this.dangTai = false;
        this.cdr.detectChanges();
      }
    });
  }

  // Danh sách bàn đã lọc & sắp xếp chuẩn (Khu A -> Khu B -> Khu VIP, ưu tiên sức chứa vừa đủ, mã B01 -> B20)
  get dsBanTrongHienThi(): BanAn[] {
    const soNguoi = Number(this.formThongTin?.get('soNguoi')?.value) || 2;
    return locVaSapXepBanDat(this.dsBanTrong, this.khuVucLoc, soNguoi);
  }

  // Phân nhóm theo khu vực khi chọn 'Tất cả khu vực'
  get nhomBanHienThi(): NhomBanTheoKhuVuc[] {
    return nhomBanTheoKhuVuc(this.dsBanTrongHienThi);
  }

  demBanTheoKhuVuc(key: string): number {
    if (key === 'TatCa') return this.dsBanTrong.length;
    return this.dsBanTrong.filter(b => chuanHoaKhuVuc(b.loai) === chuanHoaKhuVuc(key)).length;
  }

  // Chọn bàn (giữ trạng thái đang chọn rõ ràng)
  chonBan(ban: BanAn, chuyenBuocNgay = true) {
    this.banDaChon = ban;
    this.thongBaoBanThayDoi = '';
    if (chuyenBuocNgay) {
      this.buoc = 3;
      this.cuonLenDau();
    }
    this.cdr.detectChanges();
  }

  tiepTucTuBuoc2() {
    if (!this.banDaChon) return;
    this.buoc = 3;
    this.cuonLenDau();
    this.cdr.detectChanges();
  }

  sangBuoc4() {
    if (!this.banDaChon) {
      this.buoc = 2;
      this.cuonLenDau();
      return;
    }
    this.buoc = 4;
    this.cuonLenDau();
    this.capNhatTamTinhTuBackend();
    this.cdr.detectChanges();
  }

  capNhatTamTinhTuBackend() {
    if (!this.banDaChon) return;
    this.dangTinhTamTinh = true;
    this.loiTamTinh = '';
    const payload = {
      banAnId: this.banDaChon.id,
      phuongThucThanhToan: this.phuongThucThanhToan,
      danhSachMon: this.monDaChon.map(x => ({ monAnId: x.mon.id, soLuong: x.soLuong, donGia: x.mon.gia }))
    };
    this.datbanService.tinhTamTinh(payload).subscribe({
      next: res => {
        this.tamTinhServer = {
          tienCoc: res.tienCoc ?? 0,
          tongTienMon: res.tongTienMon ?? 0,
          tienCocChuan: res.tienCocChuan ?? this.banDaChon?.tienCoc ?? 0
        };
        this.dangTinhTamTinh = false;
        this.cdr.detectChanges();
      },
      error: err => {
        this.dangTinhTamTinh = false;
        this.loiTamTinh = err.error?.thongBao || 'Không thể đồng bộ tạm tính từ máy chủ.';
        this.cdr.detectChanges();
      }
    });
  }

  chuyenDenBuoc(mucTieu: number) {
    if (mucTieu >= this.buoc || this.dangTai) return;
    this.buoc = mucTieu;
    this.cuonLenDau();
    this.cdr.detectChanges();
  }

  // Getter lọc món đặt trước
  get dsMonDatHienThi(): MonAn[] {
    let list = this.dsMonAn;
    if (this.danhMucMonDat !== 'TatCa') {
      list = list.filter(m => m.danhMuc === this.danhMucMonDat);
    }
    if (this.tuKhoaMonDat.trim()) {
      const kw = this.tuKhoaMonDat.toLowerCase().trim();
      list = list.filter(m =>
        (m.tenMon && m.tenMon.toLowerCase().includes(kw)) ||
        (m.moTa && m.moTa.toLowerCase().includes(kw))
      );
    }
    return list;
  }

  soLuongMon(mon: MonAn): number {
    return this.monDaChon.find(x => x.mon.id === mon.id)?.soLuong ?? 0;
  }

  tangMon(mon: MonAn) {
    const item = this.monDaChon.find(x => x.mon.id === mon.id);
    if (item) item.soLuong++;
    else this.monDaChon.push({ mon, soLuong: 1 });
  }

  giamMon(mon: MonAn) {
    const idx = this.monDaChon.findIndex(x => x.mon.id === mon.id);
    if (idx < 0) return;
    if (this.monDaChon[idx].soLuong <= 1) this.monDaChon.splice(idx, 1);
    else this.monDaChon[idx].soLuong--;
  }

  tongTienMon(): number {
    if (this.buoc === 4 && this.tamTinhServer) return this.tamTinhServer.tongTienMon;
    return this.monDaChon.reduce((t, x) => t + x.mon.gia * x.soLuong, 0);
  }

  tienCoc(): number {
    if (this.buoc === 4 && this.tamTinhServer) return this.tamTinhServer.tienCocChuan;
    return this.banDaChon ? this.banDaChon.tienCoc : 0;
  }

  tienCocThanhToan(): number {
    if (this.buoc === 4 && this.tamTinhServer) return this.tamTinhServer.tienCoc;
    return this.phuongThucThanhToan === 'qr' ? this.tienCoc() : 0;
  }

  // BƯỚC 4: Xác nhận và đặt bàn
  xacNhanDatBan() {
    const nguoiDung = this.auth.layNguoiDung();
    if (!nguoiDung) {
      alert('Vui lòng đăng nhập để hoàn tất đặt bàn!');
      this.router.navigate(['/dang-nhap']);
      return;
    }
    if (!this.banDaChon) {
      alert('Vui lòng chọn bàn trước khi xác nhận!');
      this.buoc = 2;
      this.cdr.detectChanges();
      return;
    }

    const { ngayDen, gioDen, ghiChu, soNguoi } = this.formThongTin.value;
    if (!ngayDen || !gioDen || this.laGioDaQua(gioDen, ngayDen)) {
      alert('Khung giờ đặt bàn không còn hợp lệ. Vui lòng chọn lại thời gian!');
      this.buoc = 1;
      this.cdr.detectChanges();
      return;
    }

    const ngayGio = `${ngayDen}T${gioDen}:00`;
    const dto = {
      taiKhoanId: nguoiDung.id,
      banAnId: this.banDaChon.id,
      ngayDen: ngayGio,
      soNguoi: soNguoi,
      ghiChu: ghiChu || '',
      phuongThucThanhToan: this.phuongThucThanhToan,
      tienCoc: this.phuongThucThanhToan === 'taiquan' ? 0 : this.tienCoc(),
      danhSachMon: this.monDaChon.map(x => ({ monAnId: x.mon.id, soLuong: x.soLuong, donGia: x.mon.gia }))
    };

    this.dangTai = true;
    this.cdr.detectChanges();

    this.datbanService.taoDon(dto).subscribe({
      next: (res) => {
        this.dangTai = false;
        const tienCocServer = res.tienCoc ?? this.tienCocThanhToan();
        if (this.phuongThucThanhToan === 'qr' && tienCocServer > 0) {
          this.thanhtoanService.taoMaQR(res.maDatBan, tienCocServer).subscribe({
            next: r => {
              this.thongTinQR = r;
              this.hienQR = true;
              this.cdr.detectChanges();
            },
            error: () => {
              alert(`Đặt bàn thành công!\nMã đặt bàn: ${res.maDatBan}\nNhân viên sẽ liên hệ xác nhận.`);
              this.cdr.detectChanges();
              this.router.navigate(['/lich-su-dat-ban']);
            }
          });
        } else {
          alert(`Đặt bàn thành công!\nMã đặt bàn: ${res.maDatBan}\nNhà hàng đã ghi nhận đơn đặt bàn và sẽ liên hệ xác nhận sớm nhất.`);
          this.cdr.detectChanges();
          this.router.navigate(['/lich-su-dat-ban']);
        }
      },
      error: (err) => {
        this.dangTai = false;
        this.cdr.detectChanges();
        const msg = err.error?.thongBao || 'Đặt bàn thất bại!';
        alert(msg);
        if (err.status === 409) {
          this.banDaChon = null;
          this.tamTinhServer = null;
          this.timBanTrong();
        }
      }
    });
  }

  hoanTatVaXemLichSu() {
    this.hienQR = false;
    this.router.navigate(['/lich-su-dat-ban']);
  }

  quayLai() {
    if (this.buoc > 1) {
      this.buoc--;
      this.cuonLenDau();
      this.cdr.detectChanges();
    }
  }

  huyDatBan() {
    if (this.buoc > 1 || this.monDaChon.length > 0 || this.banDaChon) {
      if (!confirm('Bạn có chắc muốn hủy quá trình đặt bàn hiện tại và quay về trang chủ?')) {
        return;
      }
    }
    this.router.navigate(['/']);
  }

  private cuonLenDau() {
    if (typeof window !== 'undefined') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  // Helper hiển thị đồng nhất từ module tập trung
  anhBan(ban: BanAn | null): string { return layAnhBanLocal(ban); }
  anhMon(mon: MonAn | null): string { return layAnhMonLocal(mon); }
  readonly fallbackImg = ANH_DU_PHONG_LOCAL;
  maBan(ban: BanAn | null): string { return layMaBan(ban); }
  tenBanGon(ban: BanAn | null): string { return layTenBanHienThi(ban?.tenBan); }
  tenKhuVuc(loai?: string | null): string { return tenKhuVucChuan(loai); }
  laVip(loai?: string | null): boolean { return chuanHoaKhuVuc(loai) === 'VIP'; }
  formatGia(gia?: number | null): string { return dinhDangTienVND(gia); }

  ngayHienTai(): string {
    const d = new Date();
    const yyyy = d.getFullYear();
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const dd = String(d.getDate()).padStart(2, '0');
    return `${yyyy}-${mm}-${dd}`;
  }

  ngayMai(): string {
    const d = new Date();
    d.setDate(d.getDate() + 1);
    const yyyy = d.getFullYear();
    const mm = String(d.getMonth() + 1).padStart(2, '0');
    const dd = String(d.getDate()).padStart(2, '0');
    return `${yyyy}-${mm}-${dd}`;
  }

  tenDanhMuc(dm: string): string {
    const m: Record<string, string> = {
      KhaiVi: 'Khai vị',
      MonChinh: 'Món chính',
      HaiSan: 'Hải sản',
      MonChay: 'Món chay',
      TrangMieng: 'Tráng miệng',
      DoUong: 'Đồ uống'
    };
    return m[dm] || dm;
  }
}
