import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-khong-tim-thay',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <section class="page-404">
      <div class="box-404">
        <span class="kicker-404">NHÀ HÀNG PHƯƠNG NAM</span>
        <div class="code-404">404</div>
        <h1>Không tìm thấy trang</h1>
        <p>Đường dẫn bạn truy cập hiện không tồn tại hoặc đã được thay đổi. Vui lòng quay lại trang chủ hoặc khám phá thực đơn.</p>
        <div class="actions-404">
          <a routerLink="/" class="nut-chinh">Về trang chủ</a>
          <a routerLink="/thuc-don" class="nut-phu">Xem thực đơn</a>
        </div>
      </div>
    </section>
  `,
  styles: [`
    :host {
      display: block;
      background-color: var(--bg-page);
      color: var(--text-primary);
    }
    .page-404 {
      min-height: calc(100vh - 180px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 48px 20px;
    }
    .box-404 {
      max-width: 520px;
      width: 100%;
      text-align: center;
      padding: 48px 32px;
      background-color: var(--bg-surface);
      border: 1px solid var(--border-color);
      border-radius: var(--radius-lg);
    }
    .kicker-404 {
      display: inline-block;
      font-size: 0.74rem;
      font-weight: 600;
      letter-spacing: 0.18em;
      color: var(--gold);
      margin-bottom: 10px;
    }
    .code-404 {
      font-family: var(--font-serif);
      font-size: clamp(3.6rem, 8vw, 5.2rem);
      font-weight: 700;
      line-height: 1;
      color: var(--gold);
      margin-bottom: 12px;
    }
    .box-404 h1 {
      font-family: var(--font-serif);
      font-size: 1.65rem;
      margin-bottom: 10px;
    }
    .box-404 p {
      font-size: 0.92rem;
      color: var(--text-muted);
      margin-bottom: 28px;
    }
    .actions-404 {
      display: flex;
      justify-content: center;
      gap: 12px;
      flex-wrap: wrap;
    }
  `]
})
export class KhongTimThayComponent {}
