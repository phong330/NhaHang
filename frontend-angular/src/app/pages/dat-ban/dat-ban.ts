import { Component, ChangeDetectorRef, DestroyRef, HostListener, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Observable, Subscription, timeout } from 'rxjs';
import { BanService } from '../../services/ban.service';
import { MonanService } from '../../services/monan.service';
import { DatbanService, DonDaLuu, TamTinhDatBan } from '../../services/datban.service';
import { ThanhtoanService } from '../../services/thanhtoan.service';
import { AuthService } from '../../services/auth.service';
import { BanAn } from '../../models/ban-an';
import { MonAn } from '../../models/mon-an';
import { locKhungGioDatBan, ngayVietNam } from '../../services/lich-dat-ban';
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
  phuongThucThanhToan: 'taiquan' | 'qr' = 'taiquan';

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
  private daTaiThucDon = false;
  dangTaiThucDon = false;
  loiTaiThucDon = '';
  thongBaoMonTuThucDon = '';

  // QR payment info & báo giá từ Backend
  thongTinQR: any = null;
  daHetHanCoc$?: Observable<boolean>;
  dangBaoDaChuyenCoc = false;
  dangHuyDon = false;
  hienQR = false;
  tamTinhServer: TamTinhDatBan | null = null;
  dangTinhTamTinh = false;
  loiTamTinh = '';
  private soYeuCauTamTinh = 0;
  private idDonDaLuu: number | null = null;
  private banIdTuChatbot: number | null = null;
  private readonly destroyRef = inject(DestroyRef);
  private timBanSub?: Subscription;
  private taiMonSub?: Subscription;
  private khoaChoKetQua: string | null = null;
  private khoaDangGui: string | null = null;
  dsKhoaChoKetQua: string[] = [];
  dangTraCuuYeuCau = false;
  thongBaoYeuCau = '';

  get choKetQuaDatBan(): boolean {
    return this.khoaChoKetQua !== null;
  }

  get dangChoMonTuThucDon(): boolean {
    return this.monIdTuThucDon !== null && !this.daTaiThucDon;
  }

  get coMonTuThucDonDangCho(): boolean {
    return this.monIdTuThucDon !== null && !this.daTaiThucDon;
  }

  get dangXuLyDon(): boolean {
    return ((this.buoc === 4 || this.idDonDaLuu !== null) && this.dangTai) ||
      this.dangBaoDaChuyenCoc || this.dangHuyDon || this.dangTraCuuYeuCau;
  }

  @HostListener('window:beforeunload', ['$event'])
  baoTruocKhiRoiTrang(event: BeforeUnloadEvent) {
    if (this.dangXuLyDon) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  @HostListener('window:storage', ['$event'])
  dongBoKhoaYeuCauGiuaCacTab(event: StorageEvent) {
    const khoaLuu = this.khoaLuuYeuCau();
    if (!khoaLuu || (event.key !== null && event.key !== khoaLuu)) return;

    const hienCo = this.docDanhSachKhoaYeuCau();
    if (this.khoaDangGui && !hienCo.includes(this.khoaDangGui)) {
      const daGop = [this.khoaDangGui, ...hienCo];
      try {
        this.ghiDanhSachKhoaYeuCau(daGop);
      } catch { }
      this.dsKhoaChoKetQua = daGop;
      this.khoaChoKetQua = this.khoaDangGui;
    } else {
      this.dsKhoaChoKetQua = hienCo;
      if (!this.khoaDangGui) {
        this.khoaChoKetQua = hienCo[0] ?? null;
      }
    }
    this.cdr.detectChanges();
  }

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

    const ngayKhoiTao = daHetGioHomNay ? ngayVietNam(1) : homNay;
    const gioKhoiTao = daHetGioHomNay ? '11:30' : this.layGioGoiYHopLe(ngayKhoiTao);

    this.formThongTin = this.fb.group({
      ngayDen: [ngayKhoiTao, [Validators.required, this.kiemTraNgayKhongQuaKhu()]],
      gioDen: [gioKhoiTao, Validators.required],
      soNguoi: [2, [Validators.required, Validators.min(1), Validators.max(20)]],
      ghiChu: ['']
    });
    this.dsKhoaChoKetQua = this.docDanhSachKhoaYeuCau();
    this.khoaChoKetQua = this.dsKhoaChoKetQua[0] ?? null;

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
        if (!this.laKhungGioHopLe(ngay, gioChon)) {
          this.formThongTin.patchValue({ gioDen: this.layGioGoiYHopLe(ngay) }, { emitEvent: false });
        }
      }
      this.cdr.detectChanges();
    });

    // Nhận query params từ Trang chủ / Thực đơn
    this.route.queryParams.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(p => {
      if (this.dangXuLyDon || this.choKetQuaDatBan || this.idDonDaLuu !== null) return;
      const truoc = this.formThongTin.value;
      const targetNgay = p['ngay'] && p['ngay'] >= this.ngayHienTai()
        ? p['ngay'] : p['ngay'] ? ngayKhoiTao : truoc.ngayDen;
      if (p['ngay']) {
        this.formThongTin.patchValue({ ngayDen: targetNgay });
      }
      if (p['gio']) {
        const gioHopLe = this.laKhungGioHopLe(targetNgay, p['gio'])
          ? p['gio']
          : this.layGioGoiYHopLe(targetNgay);
        this.formThongTin.patchValue({ gioDen: gioHopLe });
      }
      if (p['soNguoi']) this.formThongTin.patchValue({ soNguoi: +p['soNguoi'] });
      const sau = this.formThongTin.value;
      if (this.buoc > 1 && (truoc.ngayDen !== sau.ngayDen || truoc.gioDen !== sau.gioDen || truoc.soNguoi !== sau.soNguoi)) {
        this.timBanSub?.unsubscribe();
        this.dangTai = false;
        this.banDaChon = null;
        this.dsBanTrong = [];
        ++this.soYeuCauTamTinh;
        this.tamTinhServer = null;
        this.dangTinhTamTinh = false;
        this.buoc = 1;
      }
      const monId = Number(p['monId']);
      this.monIdTuThucDon = Number.isInteger(monId) && monId > 0 ? monId : null;
      this.tuDongChonMonTuThucDon();
      if (p['khuVuc'] && ['TatCa', 'KhuA', 'KhuB', 'VIP'].includes(p['khuVuc'])) {
        this.khuVucLoc = p['khuVuc'];
      }
      const banId = Number(p['banId']);
      if (Number.isInteger(banId) && banId > 0) {
        this.banIdTuChatbot = banId;
        setTimeout(() => {
          if (this.formThongTin.valid && !this.dangXuLyDon && !this.choKetQuaDatBan && this.idDonDaLuu === null) {
            this.timBanTrong();
          }
        }, 0);
      }
    });

    // Tải danh sách món ăn đang phục vụ
    this.taiDanhSachMonAn();
  }

  taiDanhSachMonAn() {
    this.taiMonSub?.unsubscribe();
    this.dangTaiThucDon = true;
    this.loiTaiThucDon = '';
    this.taiMonSub = this.monanService.layTatCa().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ds => {
        this.dangTaiThucDon = false;
        this.daTaiThucDon = true;
        this.loiTaiThucDon = '';
        this.dsMonAn = Array.isArray(ds) ? ds.filter(m => m.conHang) : [];
        this.tuDongChonMonTuThucDon();
        this.cdr.detectChanges();
      },
      error: () => {
        this.dangTaiThucDon = false;
        // Giữ nguyên daTaiThucDon = false và monIdTuThucDon để không lặng lẽ bỏ qua món khách đã chọn từ thực đơn.
        this.loiTaiThucDon = this.monIdTuThucDon !== null
          ? 'Không tải được thực đơn nên chưa thể tự động thêm món bạn đã chọn. Vui lòng thử tải lại hoặc chọn bỏ qua món này để tiếp tục.'
          : 'Không tải được danh sách món ăn đặt trước. Bạn có thể bấm thử lại.';
        this.cdr.detectChanges();
      }
    });
  }

  boQuaMonTuThucDon() {
    this.monIdTuThucDon = null;
    this.loiTaiThucDon = '';
    this.thongBaoMonTuThucDon = '';
    if (this.buoc === 4 && !this.tamTinhServer) {
      this.capNhatTamTinhTuBackend();
    }
    this.cdr.detectChanges();
  }

  private tuDongChonMonTuThucDon() {
    if (this.monIdTuThucDon === null || !this.daTaiThucDon) return;
    if (this.dangXuLyDon || this.choKetQuaDatBan || this.idDonDaLuu !== null) {
      this.monIdTuThucDon = null;
      return;
    }
    const mon = this.dsMonAn.find(m => m.id === this.monIdTuThucDon);
    if (mon) {
      if (!this.monDaChon.some(x => x.mon.id === mon.id)) {
        this.monDaChon.push({ mon, soLuong: 1 });
        if (this.buoc === 4) this.capNhatTamTinhTuBackend();
      }
      this.thongBaoMonTuThucDon = '';
    } else {
      this.thongBaoMonTuThucDon = 'Món bạn chọn từ thực đơn hiện tạm ngừng phục vụ nên không được tự động thêm vào đơn.';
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

  private laKhungGioHopLe(ngay: string, gio: string): boolean {
    return locKhungGioDatBan(ngay).some(luot => luot.gio === gio);
  }

  get dsKhungGioHopLe() {
    const ngayChon = this.formThongTin?.get('ngayDen')?.value || this.ngayHienTai();
    return locKhungGioDatBan(ngayChon);
  }

  hetGioChoNgay(ngayStr: string): boolean {
    return locKhungGioDatBan(ngayStr).length === 0;
  }

  hetGioHomNay(): boolean {
    const ngayChon = this.formThongTin?.get('ngayDen')?.value;
    if (!ngayChon || ngayChon !== this.ngayHienTai()) return false;
    return this.hetGioChoNgay(ngayChon);
  }

  layGioGoiYHopLe(ngayStr?: string): string {
    const targetNgay = ngayStr ?? this.formThongTin?.get('ngayDen')?.value ?? this.ngayHienTai();
    return locKhungGioDatBan(targetNgay)[0]?.gio ?? '';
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

    if (!this.laKhungGioHopLe(ngayDen, gioDen)) {
      this.thongBaoLoi = 'Vui lòng chọn một lượt còn nhận đặt trước giờ đến hơn 15 phút.';
      this.cdr.detectChanges();
      return;
    }

    const ngayGio = `${ngayDen}T${gioDen}:00`;
    const banTruocDoId = this.banDaChon?.id ?? null;
    const maBanTruocDo = this.banDaChon ? layMaBan(this.banDaChon) : '';

    this.dangTai = true;
    this.buoc = 2;
    this.cdr.detectChanges();

    this.timBanSub?.unsubscribe();
    this.timBanSub = this.banService.layBanTrong(ngayGio, soNguoi).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ds => {
        const danhSach = Array.isArray(ds) ? ds : [];
        this.dsBanTrong = locVaSapXepBanDat(danhSach, 'TatCa', Number(soNguoi) || 2);

        // Kiểm tra lại bàn đã chọn trước đó hoặc bàn được chọn trực tiếp từ Chatbot
        if (this.banIdTuChatbot) {
          const banGoiY = this.dsBanTrong.find(b => b.id === this.banIdTuChatbot) || null;
          this.banIdTuChatbot = null;
          if (banGoiY) {
            this.banDaChon = banGoiY;
          } else {
            this.banDaChon = null;
            this.thongBaoBanThayDoi = 'Bàn bạn vừa chọn không còn trống ở khung giờ này. Vui lòng chọn bàn trống khác phù hợp bên dưới.';
          }
        } else if (banTruocDoId) {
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

  get sucChuaPhuHopNhat(): number {
    return this.dsBanTrongHienThi.reduce((nhoNhat, ban) => Math.min(nhoNhat, ban.sucChua), Infinity);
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

  get batBuocDatCoc(): boolean {
    if (this.tamTinhServer?.batBuocCoc !== undefined) {
      return this.tamTinhServer.batBuocCoc;
    }
    if (!this.banDaChon || (this.banDaChon.tienCoc || 0) <= 0) return false;
    const soNguoi = Number(this.formThongTin?.get('soNguoi')?.value) || 1;
    return this.laVip(this.banDaChon.loai) || soNguoi >= 6 || (this.banDaChon.sucChua || 0) >= 6 || this.monDaChon.length > 0;
  }

  get lyDoBatBuocCoc(): string {
    if (this.tamTinhServer?.lyDoBatBuocCoc) return this.tamTinhServer.lyDoBatBuocCoc;
    if (!this.banDaChon || (this.banDaChon.tienCoc || 0) <= 0) return '';
    const soNguoi = Number(this.formThongTin?.get('soNguoi')?.value) || 1;
    const lyDo: string[] = [];
    if (this.laVip(this.banDaChon.loai)) lyDo.push('phòng VIP');
    if (soNguoi >= 6 || (this.banDaChon.sucChua || 0) >= 6) lyDo.push('bàn lớn / đoàn từ 6 khách');
    if (this.monDaChon.length > 0) lyDo.push('có đặt món trước');
    return lyDo.length > 0
      ? `Đơn này bắt buộc đặt cọc VietQR (${lyDo.join(', ')}) để đảm bảo giữ bàn và chuẩn bị món.`
      : '';
  }

  sangBuoc4() {
    if (!this.banDaChon) {
      this.buoc = 2;
      this.cuonLenDau();
      return;
    }
    if (this.batBuocDatCoc) {
      this.phuongThucThanhToan = 'qr';
    }
    this.buoc = 4;
    this.cuonLenDau();
    this.capNhatTamTinhTuBackend();
    this.cdr.detectChanges();
  }

  doiPhuongThucThanhToan(phuongThuc: 'taiquan' | 'qr') {
    if (this.dangTai || this.choKetQuaDatBan || this.idDonDaLuu !== null) return;
    if (phuongThuc === 'taiquan' && this.batBuocDatCoc) return;
    this.phuongThucThanhToan = phuongThuc;
    this.capNhatTamTinhTuBackend();
  }

  capNhatTamTinhTuBackend() {
    if (!this.banDaChon) return;
    const soYeuCau = ++this.soYeuCauTamTinh;
    this.tamTinhServer = null;
    this.dangTinhTamTinh = true;
    this.loiTamTinh = '';
    const payload = {
      banAnId: this.banDaChon.id,
      soNguoi: Number(this.formThongTin?.get('soNguoi')?.value) || 1,
      phuongThucThanhToan: this.batBuocDatCoc ? 'qr' : this.phuongThucThanhToan,
      danhSachMon: this.monDaChon.map(x => ({ monAnId: x.mon.id, soLuong: x.soLuong, donGia: x.mon.gia }))
    };
    this.datbanService.tinhTamTinh(payload).subscribe({
      next: res => {
        if (soYeuCau !== this.soYeuCauTamTinh) return;
        this.tamTinhServer = res;
        if (res.batBuocCoc) {
          this.phuongThucThanhToan = 'qr';
        }
        this.dangTinhTamTinh = false;
        this.cdr.detectChanges();
      },
      error: err => {
        if (soYeuCau !== this.soYeuCauTamTinh) return;
        this.dangTinhTamTinh = false;
        this.loiTamTinh = err.error?.thongBao || 'Không thể đồng bộ tạm tính từ máy chủ.';
        this.cdr.detectChanges();
      }
    });
  }

  chuyenDenBuoc(mucTieu: number) {
    if (mucTieu >= this.buoc || this.dangTai || this.dangXuLyDon || this.idDonDaLuu !== null) return;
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

  giaMonTamTinh(mon: MonAn): number {
    return this.tamTinhServer?.chiTietMon.find(m => m.monAnId === mon.id)?.donGia ?? mon.gia;
  }

  tienCoc(): number {
    if (this.buoc === 4 && this.tamTinhServer) return this.tamTinhServer.tienCocChuan;
    return this.banDaChon ? this.banDaChon.tienCoc : 0;
  }

  tienCocThanhToan(): number {
    if (this.buoc === 4 && this.tamTinhServer) return this.tamTinhServer.tienCoc;
    return this.phuongThucThanhToan === 'qr' ? this.tienCoc() : 0;
  }

  private khoaLuuYeuCau(): string | null {
    const userId = this.auth.layNguoiDung()?.id;
    return userId ? `dat-ban-cho-ket-qua:${userId}` : null;
  }

  private docDanhSachKhoaYeuCau(): string[] {
    const khoaLuu = this.khoaLuuYeuCau();
    if (!khoaLuu) return [];
    try {
      const raw = localStorage.getItem(khoaLuu);
      if (!raw) return [];
      const trimmed = raw.trim();
      if (trimmed.startsWith('[')) {
        const parsed = JSON.parse(trimmed);
        if (Array.isArray(parsed)) {
          return Array.from(new Set(parsed.filter((x): x is string => typeof x === 'string' && x.trim().length > 0)));
        }
        return [];
      }
      return trimmed.length > 0 ? [trimmed] : [];
    } catch {
      return [];
    }
  }

  private ghiDanhSachKhoaYeuCau(ds: string[]) {
    const khoaLuu = this.khoaLuuYeuCau();
    if (!khoaLuu) return;
    const unique = Array.from(new Set(ds.filter(x => x && x.trim().length > 0)));
    if (unique.length === 0) {
      localStorage.removeItem(khoaLuu);
    } else {
      localStorage.setItem(khoaLuu, JSON.stringify(unique));
    }
  }

  private xoaKhoaYeuCau(khoa: string) {
    if (this.khoaDangGui === khoa) this.khoaDangGui = null;
    const conLai = this.docDanhSachKhoaYeuCau().filter(k => k !== khoa);
    try {
      this.ghiDanhSachKhoaYeuCau(conLai);
    } catch { }
    this.dsKhoaChoKetQua = conLai;
    this.khoaChoKetQua = conLai[0] ?? null;
    this.thongBaoYeuCau = conLai.length > 0
      ? `Còn ${conLai.length} yêu cầu đặt bàn khác chưa rõ kết quả. Bạn có thể kiểm tra hoặc hủy trước khi đặt tiếp.`
      : '';
  }

  private taoKhoaYeuCau(): string {
    // getRandomValues cũng hoạt động khi truy cập bản demo qua HTTP trong mạng nội bộ.
    const bytes = crypto.getRandomValues(new Uint8Array(16));
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;
    const hex = Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('');
    return [hex.slice(0, 8), hex.slice(8, 12), hex.slice(12, 16), hex.slice(16, 20), hex.slice(20)].join('-');
  }

  private khopMonTamTinh(tamTinh: TamTinhDatBan): boolean {
    return tamTinh.chiTietMon.length === this.monDaChon.length && this.monDaChon.every(({ mon, soLuong }) =>
      tamTinh.chiTietMon.some(m => m.monAnId === mon.id && m.soLuong === soLuong));
  }

  // BƯỚC 4: Xác nhận và đặt bàn
  xacNhanDatBan() {
    const tamTinh = this.tamTinhServer;
    if (this.dangTai || this.dangXuLyDon || this.dangTinhTamTinh || this.dangChoMonTuThucDon ||
      this.choKetQuaDatBan || !tamTinh || this.idDonDaLuu !== null) return;
    if (!this.khopMonTamTinh(tamTinh)) {
      this.capNhatTamTinhTuBackend();
      return;
    }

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
    if (!this.laKhungGioHopLe(ngayDen, gioDen)) {
      alert('Khung giờ đặt bàn không còn hợp lệ. Vui lòng chọn lại thời gian!');
      this.buoc = 1;
      this.cdr.detectChanges();
      return;
    }

    const dsKhoaCu = this.docDanhSachKhoaYeuCau();
    if (dsKhoaCu.length > 0) {
      this.dsKhoaChoKetQua = dsKhoaCu;
      this.khoaChoKetQua = dsKhoaCu[0];
      this.thongBaoYeuCau = 'Có yêu cầu đặt bàn đang chờ kết quả ở tab khác. Vui lòng kiểm tra hoặc hủy yêu cầu đó trước khi đặt tiếp.';
      this.cdr.detectChanges();
      return;
    }

    let khoa: string;
    try {
      khoa = this.taoKhoaYeuCau();
      const sauKhiGop = [...this.docDanhSachKhoaYeuCau(), khoa];
      this.ghiDanhSachKhoaYeuCau(sauKhiGop);
      this.dsKhoaChoKetQua = sauKhiGop;
    } catch {
      alert('Trình duyệt chưa thể lưu mã theo dõi. Vui lòng bật bộ nhớ trang web rồi thử lại.');
      return;
    }
    this.khoaDangGui = khoa;
    this.khoaChoKetQua = khoa;
    const ngayGio = `${ngayDen}T${gioDen}:00`;
    const dto = {
      taiKhoanId: nguoiDung.id,
      banAnId: this.banDaChon.id,
      ngayDen: ngayGio,
      soNguoi: soNguoi,
      ghiChu: ghiChu || '',
      phuongThucThanhToan: this.phuongThucThanhToan,
      tienCoc: tamTinh.tienCoc,
      khoaYeuCau: khoa,
      daXacNhanTamTinh: true,
      cheDoVietQrDemoDaXacNhan: tamTinh.cheDoVietQrDemo,
      danhSachMon: tamTinh.chiTietMon.map(({ monAnId, soLuong, donGia }) => ({ monAnId, soLuong, donGia }))
    };

    this.dangTai = true;
    this.cdr.detectChanges();

    this.datbanService.taoDon(dto).pipe(timeout(20000), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => this.xuLyDonDaLuu(khoa, res),
      error: (err) => {
        this.dangTai = false;
        if (![400, 401, 403, 404, 409, 422].includes(err.status) || err.error?.maLoi === 'yeu-cau-dang-xu-ly') {
          this.thongBaoYeuCau = 'Chưa nhận được kết quả đặt bàn. Bạn có thể kiểm tra đơn hoặc hủy yêu cầu này.';
          this.cdr.detectChanges();
          return;
        }
        this.xoaKhoaYeuCau(khoa);
        if (err.status === 409 && err.error?.maLoi === 'gia-da-thay-doi') {
          this.tamTinhServer = err.error.tamTinh;
          this.loiTamTinh = err.error.thongBao;
          this.cdr.detectChanges();
          return;
        }
        this.cdr.detectChanges();
        const msg = err.error?.thongBao || 'Đặt bàn thất bại!';
        alert(msg);
        if (err.status === 409 && err.error?.maLoi !== 'vuot-gioi-han-khong-coc') {
          this.banDaChon = null;
          this.tamTinhServer = null;
          this.timBanTrong();
        }
      }
    });
  }

  kiemTraYeuCau() {
    const khoa = this.khoaChoKetQua;
    if (!khoa || this.dangTai || this.dangXuLyDon) return;
    this.dangTraCuuYeuCau = true;
    this.datbanService.layYeuCau(khoa).pipe(timeout(20000), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: res => {
        this.dangTraCuuYeuCau = false;
        this.xuLyDonDaLuu(khoa, res);
      },
      error: err => {
        this.dangTraCuuYeuCau = false;
        if (err.error?.maLoi === 'yeu-cau-da-huy') {
          this.xoaKhoaYeuCau(khoa);
          alert(err.error.thongBao);
        } else {
          this.thongBaoYeuCau = err.status === 404
            ? 'Chưa tìm thấy đơn. Bạn có thể kiểm tra lại hoặc hủy để yêu cầu đến trễ không tạo đơn.'
            : err.error?.thongBao || 'Chưa kiểm tra được kết quả. Vui lòng thử lại.';
        }
        this.cdr.detectChanges();
      }
    });
  }

  private xuLyDonDaLuu(khoa: string, res: DonDaLuu) {
    this.idDonDaLuu = res.donId;
    if (res.trangThai !== 'DaHuy' && res.trangThaiCoc === 'ChuaThanhToan' && res.tienCoc > 0) {
      this.dangTai = true;
      this.thanhtoanService.taoMaQR(res.maDatBan).pipe(timeout(20000), takeUntilDestroyed(this.destroyRef)).subscribe({
        next: r => {
          this.xoaKhoaYeuCau(khoa);
          this.dangTai = false;
          this.thongTinQR = r;
          this.daHetHanCoc$ = this.thanhtoanService.theoDoiHanCoc(r.hanCocLuc);
          this.hienQR = true;
          this.cdr.detectChanges();
        },
        error: err => {
          this.dangTai = false;
          const thongBao = err.error?.thongBao || 'Chưa lấy được mã VietQR. Bạn có thể thử lại trong lịch sử đặt bàn.';
          alert(`Đơn ${res.maDatBan} đã được lưu.\n${thongBao}`);
          this.xoaKhoaYeuCau(khoa);
          this.cdr.detectChanges();
          this.router.navigate(['/lich-su-dat-ban']);
        }
      });
    } else {
      this.dangTai = false;
      const thongBao = res.trangThai === 'DaHuy' ? 'Đơn đã hủy hoặc đã hết hạn giữ bàn.' : 'Nhà hàng đã ghi nhận đơn của bạn.';
      alert(`Mã đặt bàn: ${res.maDatBan}\n${thongBao}`);
      this.xoaKhoaYeuCau(khoa);
      this.cdr.detectChanges();
      this.router.navigate(['/lich-su-dat-ban']);
    }
  }

  baoDaChuyenCoc() {
    if (this.dangXuLyDon || this.thongTinQR?.cheDoTest || !this.thongTinQR?.maDatBan) return;

    this.dangBaoDaChuyenCoc = true;
    this.thanhtoanService.baoDaChuyenCoc(this.thongTinQR.maDatBan).subscribe({
      next: res => {
        this.dangBaoDaChuyenCoc = false;
        alert(res.thongBao);
        this.hoanTatVaXemLichSu();
      },
      error: err => {
        this.dangBaoDaChuyenCoc = false;
        alert(err.error?.thongBao || 'Chưa gửi được thông báo chuyển cọc. Vui lòng thử lại!');
        this.cdr.detectChanges();
      }
    });
  }

  hoanTatVaXemLichSu() {
    if (this.dangXuLyDon) return;
    this.hienQR = false;
    this.router.navigate(['/lich-su-dat-ban']);
  }

  quayLai() {
    if (this.dangTai || this.dangXuLyDon || this.idDonDaLuu !== null) return;
    if (this.buoc > 1) {
      this.buoc--;
      this.cuonLenDau();
      this.cdr.detectChanges();
    }
  }

  huyDatBan() {
    if (this.dangTai || this.dangXuLyDon) return;
    const khoa = this.khoaChoKetQua;
    if (khoa) {
      if (!confirm('Bạn có chắc muốn hủy yêu cầu đặt bàn này?')) return;
      this.dangHuyDon = true;
      this.datbanService.huyYeuCau(khoa).pipe(timeout(20000), takeUntilDestroyed(this.destroyRef)).subscribe({
        next: res => {
          this.dangHuyDon = false;
          this.xoaKhoaYeuCau(khoa);
          alert(res.thongBao);
          this.cdr.detectChanges();
          this.router.navigate(['/']);
        },
        error: err => {
          this.dangHuyDon = false;
          this.thongBaoYeuCau = err.error?.thongBao || 'Chưa xác nhận được yêu cầu đã hủy. Vui lòng thử lại.';
          this.cdr.detectChanges();
        }
      });
      return;
    }
    if (this.idDonDaLuu !== null) {
      if (!confirm('Bạn có chắc muốn hủy đơn đặt bàn đã lưu?')) return;
      this.dangHuyDon = true;
      this.datbanService.capNhatTrangThai(this.idDonDaLuu, 'DaHuy').subscribe({
        next: () => {
          this.dangHuyDon = false;
          this.hienQR = false;
          alert('Đã hủy đơn đặt bàn!');
          this.cdr.detectChanges();
          this.router.navigate(['/lich-su-dat-ban']);
        },
        error: err => {
          this.dangHuyDon = false;
          alert(err.error?.thongBao || 'Chưa thể hủy đơn. Vui lòng thử lại!');
          this.cdr.detectChanges();
        }
      });
      return;
    }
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
    return ngayVietNam();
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
