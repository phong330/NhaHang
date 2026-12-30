import { CanDeactivateFn, Routes } from '@angular/router';
import { adminGuard } from './guards/admin.guard';
import { staffGuard } from './guards/staff.guard';
import { dangNhapGuard } from './guards/dangnhap.guard';
import { TrangchuComponent } from './pages/trangchu/trangchu';
import type { DatBanComponent } from './pages/dat-ban/dat-ban';

const doiLuuDon: CanDeactivateFn<DatBanComponent> = component => !component.dangXuLyDon;

export const routes: Routes = [
  { path: '', component: TrangchuComponent },
  {
    path: 'thuc-don',
    loadComponent: () => import('./pages/thuc-don/thuc-don').then(m => m.ThucDonComponent)
  },
  {
    path: 'dat-ban',
    canActivate: [dangNhapGuard],
    canDeactivate: [doiLuuDon],
    loadComponent: () => import('./pages/dat-ban/dat-ban').then(m => m.DatBanComponent)
  },
  {
    path: 'lich-su-dat-ban',
    canActivate: [dangNhapGuard],
    loadComponent: () => import('./pages/lich-su-dat-ban/lich-su-dat-ban').then(m => m.LichSuDatBanComponent)
  },
  {
    path: 'dang-nhap',
    loadComponent: () => import('./pages/dangnhap/dangnhap').then(m => m.DangnhapComponent)
  },
  {
    path: 'admin',
    canActivate: [adminGuard],
    loadComponent: () => import('./pages/admin/admin').then(m => m.AdminComponent)
  },
  {
    path: 'staff',
    canActivate: [staffGuard],
    loadComponent: () => import('./pages/staff/staff').then(m => m.StaffComponent)
  },
  {
    path: 'thanh-toan-ket-qua',
    loadComponent: () => import('./pages/thanh-toan-ket-qua/thanh-toan-ket-qua').then(m => m.ThanhToanKetQuaComponent)
  },
  {
    path: '**',
    loadComponent: () => import('./pages/khong-tim-thay/khong-tim-thay').then(m => m.KhongTimThayComponent)
  }
];
