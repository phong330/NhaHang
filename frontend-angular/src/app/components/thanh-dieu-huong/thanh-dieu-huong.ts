import { Component, ElementRef, HostListener } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { CommonModule } from '@angular/common';
import { AuthService } from '../../services/auth.service';
import { ThemeService } from '../../services/theme.service';

@Component({
  selector: 'app-thanh-dieu-huong',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive],
  templateUrl: './thanh-dieu-huong.html',
  styleUrls: ['./thanh-dieu-huong.css']
})
export class ThanhDieuHuongComponent {
  hienMenu = false;
  hienMenuUser = false;

  constructor(
    public auth: AuthService,
    public theme: ThemeService,
    private router: Router,
    private elRef: ElementRef<HTMLElement>
  ) {}

  get nguoiDung() { return this.auth.layNguoiDung(); }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent) {
    if (!this.hienMenuUser && !this.hienMenu) return;
    const target = event.target as HTMLElement | null;
    if (target && !this.elRef.nativeElement.contains(target)) {
      this.hienMenuUser = false;
      this.hienMenu = false;
    }
  }

  dangXuat() {
    this.auth.dangXuat();
    this.hienMenuUser = false;
    this.hienMenu = false;
    this.router.navigate(['/dang-nhap']);
  }
}
