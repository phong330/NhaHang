import { Component, OnInit, ChangeDetectorRef, DestroyRef, ElementRef, ViewChild, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { RouterLink, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { interval } from 'rxjs';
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

  anhHero = [{ id: 0, url: '/images/hero/hero-fine-dining-nhe.jpg', alt: 'Bàn tiệc tại Nhà hàng Phương Nam' }];
  monDacBiet: MonAn | null = null;
  dsMonCoAnh: MonAn[] = [];
  tamDungAnh = false;
  readonly fallbackImg = ANH_DU_PHONG_LOCAL;
  private readonly destroyRef = inject(DestroyRef);
  private viTriAnh = -1;
  private dangDoiAnh = false;
  private readonly anhTaiLoi = new Set<number>();

  @ViewChild('vungAnhNoiBat', { static: true }) vungAnhNoiBat!: ElementRef<HTMLElement>;

  constructor(
    private monanService: MonanService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    this.taiMonNoiBat();
    this.khoiTaoNgayGio();

    this.tamDungAnh = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    interval(7000).pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (this.tamDungAnh || document.hidden || this.dsMonCoAnh.length < 2) return;
      const vungAnh = this.vungAnhNoiBat.nativeElement;
      if (vungAnh.matches(':hover') || vungAnh.contains(document.activeElement)) return;
      const { top, bottom } = vungAnh.getBoundingClientRect();
      if (bottom > 0 && top < window.innerHeight) void this.doiAnhNoiBat(1);
    });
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
    this.monanService.layNoiBat().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ds => {
        this.dsMonNoiBat = Array.isArray(ds) ? ds.slice(0, 6) : [];
        const monDau = this.dsMonNoiBat.find(m => m.id === 9) ||
          this.dsMonNoiBat.find(m => m.danhMuc === 'MonChinh' || m.danhMuc === 'HaiSan');
        const monCoAnh = this.dsMonNoiBat.filter(m => layAnhMonLocal(m) !== this.fallbackImg);
        this.dsMonCoAnh = monDau && monCoAnh.includes(monDau)
          ? [monDau, ...monCoAnh.filter(m => m.id !== monDau.id)]
          : monCoAnh;
        void this.doiAnhNoiBat(1);
        this.cdr.detectChanges();
      },
      error: () => {}
    });
  }

  async doiAnhNoiBat(huong: -1 | 1) {
    const soAnh = this.dsMonCoAnh.length;
    if (this.dangDoiAnh || soAnh === 0) return;

    for (let buoc = 1; buoc <= soAnh; buoc++) {
      const viTri = (this.viTriAnh + huong * buoc + soAnh * 2) % soAnh;
      const mon = this.dsMonCoAnh[viTri];
      if (viTri === this.viTriAnh || this.anhTaiLoi.has(mon.id)) continue;
      const url = layAnhMonLocal(mon);
      this.dangDoiAnh = true;
      const anh = new Image();
      anh.src = url;
      try {
        await anh.decode();
        if (this.destroyRef.destroyed) return;
        this.anhHero = [...this.anhHero.slice(-1), { id: mon.id, url, alt: mon.tenMon }];
        this.monDacBiet = mon;
        this.viTriAnh = viTri;
        this.cdr.markForCheck();
        return;
      } catch {
        this.anhTaiLoi.add(mon.id);
      } finally {
        this.dangDoiAnh = false;
      }
    }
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
    return layAnhMonLocal(mon, 'the');
  }

  ngayHienTai(): string {
    return ngayVietNam();
  }
}
