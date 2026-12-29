import { Component, OnInit, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MonanService } from '../../services/monan.service';
import { MonAn } from '../../models/mon-an';
import { ANH_DU_PHONG_LOCAL, layAnhMonLocal } from '../../services/mon-an-hinh-anh.helper';

@Component({
  selector: 'app-trangchu',
  standalone: true,
  imports: [CommonModule, RouterLink, FormsModule],
  templateUrl: './trangchu.html',
  styleUrls: ['./trangchu.css']
})
export class TrangchuComponent implements OnInit {
  dsMonNoiBat: MonAn[] = [];
  ngayDatNhanh = '';
  gioDatNhanh = '18:00';
  soNguoiNhanh = 2;

  readonly anhHeroMon = '/images/hero/hero-fine-dining.jpg';
  readonly fallbackImg = ANH_DU_PHONG_LOCAL;

  dsKhungGioNhanh = [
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
    { gio: '20:30', label: '20:30 (Ca tối - Đặt bàn cuối)' }
  ];

  constructor(
    private monanService: MonanService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.taiMonNoiBat();
    this.khoiTaoNgayGio();
  }

  get monDacBiet(): MonAn | null {
    if (this.dsMonNoiBat.length === 0) return null;
    return (
      this.dsMonNoiBat.find(m => m.id === 9) ||
      this.dsMonNoiBat.find(m => m.danhMuc === 'MonChinh' || m.danhMuc === 'HaiSan') ||
      this.dsMonNoiBat[0]
    );
  }

  khoiTaoNgayGio() {
    const homNay = this.ngayHienTai();
    const conGioHomNay = this.dsKhungGioNhanh.filter(s => !this.laGioDaQua(s.gio, homNay));
    if (conGioHomNay.length === 0) {
      this.ngayDatNhanh = this.ngayMai();
      this.gioDatNhanh = '11:30';
    } else {
      this.ngayDatNhanh = homNay;
      this.gioDatNhanh = conGioHomNay[0].gio;
    }
  }

  laGioDaQua(gioStr: string, ngayStr?: string): boolean {
    const ngayChon = ngayStr || this.ngayDatNhanh;
    if (!ngayChon) return false;
    const homNay = this.ngayHienTai();
    if (ngayChon > homNay) return false;
    if (ngayChon < homNay) return true;

    const [gio, phut] = (gioStr || '00:00').split(':').map(Number);
    const now = new Date();
    return (gio * 60 + phut) <= (now.getHours() * 60 + now.getMinutes() + 15);
  }

  get dsKhungGioHopLe() {
    return this.dsKhungGioNhanh.filter(s => !this.laGioDaQua(s.gio, this.ngayDatNhanh));
  }

  onDoiNgayNhanh() {
    const hopLe = this.dsKhungGioHopLe;
    if (hopLe.length === 0) {
      this.gioDatNhanh = '';
    } else if (!hopLe.some(s => s.gio === this.gioDatNhanh)) {
      this.gioDatNhanh = hopLe[0].gio;
    }
  }

  taiMonNoiBat() {
    this.monanService.layNoiBat().subscribe({
      next: ds => {
        this.dsMonNoiBat = Array.isArray(ds) ? ds.slice(0, 6) : [];
        this.cdr.detectChanges();
      },
      error: () => {}
    });
  }

  datBanNhanh() {
    if (!this.ngayDatNhanh || this.ngayDatNhanh < this.ngayHienTai()) {
      this.ngayDatNhanh = this.ngayHienTai();
    }
    const hopLe = this.dsKhungGioHopLe;
    if (hopLe.length === 0) {
      this.ngayDatNhanh = this.ngayMai();
      this.gioDatNhanh = '11:30';
    } else if (!hopLe.some(s => s.gio === this.gioDatNhanh)) {
      this.gioDatNhanh = hopLe[0].gio;
    }
    this.router.navigate(['/dat-ban'], {
      queryParams: { ngay: this.ngayDatNhanh, gio: this.gioDatNhanh, soNguoi: this.soNguoiNhanh }
    });
  }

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

  formatGia(gia: number): string {
    return (gia || 0).toLocaleString('vi-VN') + 'đ';
  }

  anhMon(mon: MonAn): string {
    return layAnhMonLocal(mon);
  }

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
}
