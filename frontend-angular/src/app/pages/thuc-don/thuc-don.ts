import { Component, OnInit, ChangeDetectorRef, ViewChild, ElementRef, HostListener } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MonanService } from '../../services/monan.service';
import { MonAn } from '../../models/mon-an';
import { ANH_DU_PHONG_LOCAL, layAnhMonLocal } from '../../services/mon-an-hinh-anh.helper';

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
  dangTai = true;
  tuKhoaTimKiem = '';
  sapXepGia: '' | 'tang' | 'giam' = '';
  trangHienTai = 1;
  readonly soMonMoiTrang = 12;

  monDangXem: MonAn | null = null;

  @ViewChild('dauDanhSachMon') dauDanhSachMon?: ElementRef<HTMLElement>;

  cacDanhMuc = [
    { key: 'TatCa', ten: 'Tất cả' },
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
    this.dangTai = true;
    this.cdr.markForCheck();
    this.monanService.layTatCa(this.danhMucChon).subscribe({
      next: ds => {
        this.dsMonAn = Array.isArray(ds) ? ds : [];
        this.dangTai = false;
        this.cdr.detectChanges();
      },
      error: err => {
        console.error('Lỗi khi tải thực đơn:', err);
        this.dangTai = false;
        this.cdr.detectChanges();
      }
    });
  }

  chonDanhMuc(dm: string) {
    this.danhMucChon = dm;
    this.trangHienTai = 1;
    this.taiMon();
  }

  onThayDoiBoLoc() {
    this.trangHienTai = 1;
  }

  get dsMonHienThi(): MonAn[] {
    let ketQua = [...this.dsMonAn];

    if (this.tuKhoaTimKiem.trim()) {
      const kw = this.tuKhoaTimKiem.toLowerCase().trim();
      ketQua = ketQua.filter(m =>
        (m.tenMon && m.tenMon.toLowerCase().includes(kw)) ||
        (m.moTa && m.moTa.toLowerCase().includes(kw))
      );
    }

    if (this.sapXepGia === 'tang') {
      ketQua.sort((a, b) => (a.gia || 0) - (b.gia || 0));
    } else if (this.sapXepGia === 'giam') {
      ketQua.sort((a, b) => (b.gia || 0) - (a.gia || 0));
    }

    return ketQua;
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
    this.trangHienTai = 1;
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
