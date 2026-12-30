import { Component } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, EMPTY, of, switchMap } from 'rxjs';
import { ThanhtoanService } from '../../services/thanhtoan.service';

@Component({
  selector: 'app-thanh-toan-ket-qua',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './thanh-toan-ket-qua.html',
  styleUrls: ['./thanh-toan-ket-qua.css']
})
export class ThanhToanKetQuaComponent {
  maDatBan = '';
  thanhCong = false;
  giaLap = false;
  dangKiemTra = false;
  maLoi = '';

  constructor(route: ActivatedRoute, thanhToan: ThanhtoanService) {
    route.queryParamMap.pipe(switchMap(p => {
      this.maDatBan = p.get('maDatBan')?.trim() || '';
      this.maLoi = p.get('maLoi') || '';
      this.giaLap = p.get('trangThai') === 'demo' || p.get('cheDo') === 'test';
      this.thanhCong = false;
      this.dangKiemTra = !this.giaLap && !!this.maDatBan && p.get('trangThai') === 'success';
      if (!this.dangKiemTra) return EMPTY;

      return thanhToan.layKetQuaVnPay(this.maDatBan).pipe(catchError(() => of(null)));
    }), takeUntilDestroyed()).subscribe(ketQua => {
      this.dangKiemTra = false;
      this.thanhCong = ketQua?.daXacNhanCoc === true;
      if (!this.thanhCong) this.maLoi = 'cho-doi-soat';
    });
  }
}
