import { AfterViewInit, Component, DestroyRef, ElementRef, ViewChild, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule, FormBuilder, FormGroup, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService, KetQuaDangNhap } from '../../services/auth.service';
import { timeout } from 'rxjs';

interface GoogleSignIn {
  accounts: { id: {
    initialize(options: { client_id: string; callback: (result: { credential?: string }) => void }): void;
    renderButton(element: HTMLElement, options: { theme: string; size: string; text: string; shape: string }): void;
  } };
}

let dangTaiThuVienGoogle: Promise<GoogleSignIn> | undefined;

function taiThuVienGoogle(): Promise<GoogleSignIn> {
  const trinhDuyet = window as Window & { google?: GoogleSignIn };
  if (trinhDuyet.google) return Promise.resolve(trinhDuyet.google);
  if (dangTaiThuVienGoogle) return dangTaiThuVienGoogle;

  dangTaiThuVienGoogle = new Promise<GoogleSignIn>((resolve, reject) => {
    const script = document.createElement('script');
    const loi = () => {
      window.clearTimeout(henGio);
      script.remove();
      reject(new Error('Không tải được Google Sign-In.'));
    };
    const henGio = window.setTimeout(loi, 8000);
    script.src = 'https://accounts.google.com/gsi/client';
    script.async = true;
    script.onerror = loi;
    script.onload = () => {
      window.clearTimeout(henGio);
      if (trinhDuyet.google) resolve(trinhDuyet.google);
      else loi();
    };
    document.head.appendChild(script);
  }).catch(error => {
    dangTaiThuVienGoogle = undefined;
    throw error;
  });
  return dangTaiThuVienGoogle;
}

@Component({
  selector: 'app-dangnhap',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule],
  templateUrl: './dangnhap.html',
  styleUrls: ['./dangnhap.css']
})
export class DangnhapComponent implements AfterViewInit {
  dangMoDangKy = false;
  daBamDangNhap = false;
  daBamDangKy = false;
  formDangNhap: FormGroup;
  formDangKy: FormGroup;

  private returnUrl = '';
  private readonly destroyRef = inject(DestroyRef);
  @ViewChild('nutGoogle') private nutGoogle!: ElementRef<HTMLElement>;
  thongBaoGoogle = '';
  hienNutGoogle = false;

  constructor(
    private fb: FormBuilder,
    public auth: AuthService,
    private router: Router,
    private route: ActivatedRoute
  ) {
    this.returnUrl = this.route.snapshot.queryParams['returnUrl'] || '';
    this.formDangNhap = this.fb.group({
      email: ['', [Validators.required, Validators.email]],
      matKhau: ['', [Validators.required, Validators.minLength(6)]]
    });
    this.formDangKy = this.fb.group({
      hoTen: ['', Validators.required],
      email: ['', [Validators.required, Validators.email]],
      soDienThoai: [''],
      matKhau: ['', [Validators.required, Validators.minLength(6)]]
    });

  }

  ngAfterViewInit() {
    this.auth.layCauHinhGoogle(window.location.origin).pipe(timeout(5000), takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ({ clientId }) => {
        if (clientId) void this.khoiTaoGoogle(clientId);
        else this.thongBaoGoogle = 'Google chưa được bật cho địa chỉ này. Bạn có thể đăng nhập bằng email.';
      },
      error: () => { this.thongBaoGoogle = 'Chưa kiểm tra được đăng nhập Google. Bạn có thể đăng nhập bằng email.'; }
    });
  }

  private async khoiTaoGoogle(clientId: string) {
    try {
      const google = await taiThuVienGoogle();
      if (this.destroyRef.destroyed) return;
      google.accounts.id.initialize({
        client_id: clientId,
        callback: (res) => {
          if (!res.credential || this.destroyRef.destroyed) return;
          this.auth.dangNhapGoogle(res.credential).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
            next: r => this.xuLyDangNhapThanhCong(r),
            error: err => alert(err.error?.message || 'Đăng nhập Google thất bại!')
          });
        }
      });
      this.hienNutGoogle = true;
      google.accounts.id.renderButton(this.nutGoogle.nativeElement, { theme:'outline', size:'large', text:'signin_with', shape:'pill' });
    } catch {
      if (!this.destroyRef.destroyed) {
        this.hienNutGoogle = false;
        this.thongBaoGoogle = 'Chưa tải được đăng nhập Google. Bạn có thể đăng nhập bằng email.';
      }
    }
  }

  xuLyDangNhapThanhCong(ketQua: KetQuaDangNhap) {
    if (!this.auth.luuDangNhap(ketQua)) {
      alert('Không nhận được phiên đăng nhập hợp lệ. Vui lòng đăng nhập lại.');
      return;
    }

    const vaiTro = ketQua.user.vaiTro;
    if (vaiTro === 'Admin' || vaiTro === 'QuanLy') {
      this.router.navigate(['/admin']);
    } else if (vaiTro === 'Staff' || vaiTro === 'NhanVien') {
      this.router.navigate(['/staff']);
    } else {
      const safeReturn = this.returnUrl && this.returnUrl.startsWith('/') && !this.returnUrl.startsWith('//')
        && !this.returnUrl.startsWith('/admin') && !this.returnUrl.startsWith('/staff')
        ? this.returnUrl
        : '/';
      this.router.navigateByUrl(safeReturn);
    }
  }

  dangNhap() {
    this.daBamDangNhap = true;
    if (this.formDangNhap.invalid) {
      this.formDangNhap.markAllAsTouched();
      return;
    }
    this.auth.dangNhap(this.formDangNhap.value).subscribe({
      next: r => this.xuLyDangNhapThanhCong(r),
      error: (err: any) => alert(err.error?.message || 'Email hoặc mật khẩu không đúng!')
    });
  }

  dangKy() {
    this.daBamDangKy = true;
    if (this.formDangKy.invalid) {
      this.formDangKy.markAllAsTouched();
      return;
    }
    this.auth.dangKy(this.formDangKy.value).subscribe({
      next: () => { 
        alert('Đăng ký thành công! Vui lòng đăng nhập.'); 
        this.dangMoDangKy = false; 
        this.daBamDangKy = false;
        this.formDangKy.reset(); 
      },
      error: (err: any) => alert(err.error?.message || 'Email đã tồn tại!')
    });
  }
}
