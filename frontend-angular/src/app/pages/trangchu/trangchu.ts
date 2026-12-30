import { Component, OnInit, ChangeDetectorRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MonanService } from '../../services/monan.service';
import { MonAn } from '../../models/mon-an';
import { locKhungGioDatBan, ngayVietNam } from '../../services/lich-dat-ban';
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
    const conGioHomNay = locKhungGioDatBan(homNay);
    if (conGioHomNay.length === 0) {
      this.ngayDatNhanh = ngayVietNam(1);
      this.gioDatNhanh = '11:30';
    } else {
      this.ngayDatNhanh = homNay;
      this.gioDatNhanh = conGioHomNay[0].gio;
    }
  }

  get dsKhungGioHopLe() {
    return locKhungGioDatBan(this.ngayDatNhanh);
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
      this.ngayDatNhanh = ngayVietNam(1);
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
    return ngayVietNam();
  }
}
