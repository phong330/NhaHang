import { Component, OnInit, ChangeDetectorRef, ViewChild, ElementRef, HostListener, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { timer } from 'rxjs';
import { MonanService } from '../../services/monan.service';
import { MonAn } from '../../models/mon-an';
import { ANH_DU_PHONG_LOCAL, layAnhMonLocal } from '../../services/mon-an-hinh-anh.helper';
import { ngayVietNam } from '../../services/lich-dat-ban';

@Component({
  selector: 'app-thuc-don',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './thuc-don.html',
  styleUrls: ['./thuc-don.css']
})
export class ThucDonComponent implements OnInit {
  danhMucChon = 'TatCa';
  dsMonAn: MonAn[] = [];
  dsMonHienThi: MonAn[] = [];
  dangTai = true;
  loiTaiMon = false;
  tuKhoaTimKiem = '';
  sapXepGia: '' | 'tang' | 'giam' = '';
  trangHienTai = 1;
  readonly soMonMoiTrang = 12;
  private readonly destroyRef = inject(DestroyRef);
  private ngayTaiMon = '';

  monDangXem: MonAn | null = null;

  @ViewChild('dauDanhSachMon') dauDanhSachMon?: ElementRef<HTMLElement>;

  cacDanhMuc = [
    { key: 'TatCa', ten: 'Tất cả' },
    { key: 'HomNay', ten: 'Món hôm nay' },
    { key: 'KhaiVi', ten: 'Khai vị' },
    { key: 'MonChinh', ten: 'Món chính' },
    { key: 'HaiSan', ten: 'Hải sản' },
    { key: 'MonChay', ten: 'Món chay' },
    { key: 'DoUong', ten: 'Đồ uống' },
    { key: 'TrangMieng', ten: 'Tráng miệng' }
  ];

  constructor(
    private monanService: MonanService,
    public router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.taiMon();
    const motNgayMs = 24 * 60 * 60 * 1000;
    const nuaDemVietNam = new Date(`${ngayVietNam(1)}T00:00:00+07:00`);
    timer(nuaDemVietNam, motNgayMs).pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.capNhatMonHomNay();
    });
  }

  @HostListener('document:visibilitychange')
  khiQuayLaiTrang(): void {
    if (!document.hidden) this.capNhatMonHomNay();
  }

  private capNhatMonHomNay(): void {
    if (this.danhMucChon === 'HomNay' && this.ngayTaiMon !== ngayVietNam()) this.taiMon();
  }

  @HostListener('document:keydown.escape')
  onEsc() {
    if (this.monDangXem) {
      this.monDangXem = null;
    }
  }

  moChiTietMon(mon: MonAn) {
    this.monDangXem = mon;
  }

  dongChiTietMon() {
    this.monDangXem = null;
  }

  taiMon() {
    this.ngayTaiMon = ngayVietNam();
    this.dangTai = true;
    this.loiTaiMon = false;
    this.cdr.markForCheck();
    this.monanService.layTatCa().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ds => {
        this.dsMonAn = Array.isArray(ds) ? ds : [];
        this.capNhatDanhSachMon();
        this.dangTai = false;
        this.cdr.detectChanges();
      },
      error: () => {
        this.loiTaiMon = true;
        this.dangTai = false;
        this.cdr.detectChanges();
      }
    });
  }

  chonDanhMuc(dm: string) {
    this.danhMucChon = dm;
    this.capNhatDanhSachMon();
    this.capNhatMonHomNay();
  }

  capNhatDanhSachMon() {
    this.trangHienTai = 1;
    const danhMuc = this.danhMucChon.toLowerCase();
    const homNay = ngayVietNam();
    let ketQua = danhMuc === 'tatca'
      ? [...this.dsMonAn]
      : danhMuc === 'homnay'
        ? this.dsMonAn.filter(m => m.conHang && m.ngayPhucVu?.slice(0, 10) === homNay)
        : this.dsMonAn.filter(m => m.danhMuc?.trim().toLowerCase() === danhMuc);

    if (this.tuKhoaTimKiem.trim()) {
      const kw = this.chuanHoaTuKhoa(this.tuKhoaTimKiem.trim());
      ketQua = ketQua.filter(m =>
        this.chuanHoaTuKhoa(m.tenMon || '').includes(kw) ||
        this.chuanHoaTuKhoa(m.moTa || '').includes(kw)
      );
    }

    if (this.sapXepGia === 'tang') {
      ketQua.sort((a, b) => (a.gia || 0) - (b.gia || 0));
    } else if (this.sapXepGia === 'giam') {
      ketQua.sort((a, b) => (b.gia || 0) - (a.gia || 0));
    }

    this.dsMonHienThi = ketQua;
  }

  private chuanHoaTuKhoa(chuoi: string): string {
    return chuoi.toLowerCase().normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g, 'd');
  }

  get tongSoTrang(): number {
    return Math.max(1, Math.ceil(this.dsMonHienThi.length / this.soMonMoiTrang));
  }

  get trangHopLe(): number {
    return Math.min(Math.max(1, this.trangHienTai), this.tongSoTrang);
  }

  get dsMonTrangHienTai(): MonAn[] {
    const start = (this.trangHopLe - 1) * this.soMonMoiTrang;
    return this.dsMonHienThi.slice(start, start + this.soMonMoiTrang);
  }

  get chiSoBatDau(): number {
    if (this.dsMonHienThi.length === 0) return 0;
    return (this.trangHopLe - 1) * this.soMonMoiTrang + 1;
  }

  get chiSoKetThuc(): number {
    return Math.min(this.trangHopLe * this.soMonMoiTrang, this.dsMonHienThi.length);
  }

  get danhSachTrang(): number[] {
    return Array.from({ length: this.tongSoTrang }, (_, i) => i + 1);
  }

  chuyenTrang(trang: number) {
    if (trang < 1 || trang > this.tongSoTrang || trang === this.trangHopLe) return;
    this.trangHienTai = trang;
    if (this.dauDanhSachMon?.nativeElement) {
      this.dauDanhSachMon.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }

  xoaTimKiem() {
    this.tuKhoaTimKiem = '';
    this.capNhatDanhSachMon();
  }

  datBanVoiMon(mon: MonAn) {
    this.monDangXem = null;
    this.router.navigate(['/dat-ban'], { queryParams: { monId: mon.id } });
  }

  formatGia(gia: number): string {
    return (gia || 0).toLocaleString('vi-VN') + 'đ';
  }

  anhMon(mon: MonAn): string {
    return layAnhMonLocal(mon);
  }

  anhTheMon(mon: MonAn): string {
    return layAnhMonLocal(mon, 'the');
  }

  theoDoiMon(_chiSo: number, mon: MonAn): number {
    return mon.id;
  }

  readonly fallbackImg = ANH_DU_PHONG_LOCAL;

  tenDanhMuc(dm: string): string {
    const map: Record<string, string> = {
      KhaiVi: 'Khai vị',
      MonChinh: 'Món chính',
      HaiSan: 'Hải sản',
      MonChay: 'Món chay',
      TrangMieng: 'Tráng miệng',
      DoUong: 'Đồ uống'
    };
    return map[dm] || dm;
  }
}
