import { bootstrapApplication } from '@angular/platform-browser';
import { provideRouter, RouterOutlet, Router, NavigationEnd, withInMemoryScrolling, withPreloading, PreloadAllModules } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { Component, provideZoneChangeDetection } from '@angular/core';
import { CommonModule } from '@angular/common';
import { filter } from 'rxjs';
import { routes } from './app/app.routes';
import { ThanhDieuHuongComponent } from './app/components/thanh-dieu-huong/thanh-dieu-huong';
import { ChanTrangComponent } from './app/components/chan-trang/chan-trang';
import { ChatbotComponent } from './app/components/chatbot/chatbot';
import { ThemeService } from './app/services/theme.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, RouterOutlet, ThanhDieuHuongComponent, ChanTrangComponent, ChatbotComponent],
  template: `
    <div class="app-shell">
      <app-thanh-dieu-huong *ngIf="!laTrangAdmin"></app-thanh-dieu-huong>
      <main class="app-main">
        <router-outlet></router-outlet>
      </main>
      <app-chan-trang *ngIf="!laTrangAdmin"></app-chan-trang>
      @if (!laTrangAdmin) {
        @defer (on idle) {
          <app-chatbot></app-chatbot>
        }
      }
    </div>
  `,
  styles: [`
    .app-shell {
      min-height: 100vh;
      display: flex;
      flex-direction: column;
      background-color: var(--bg-page);
      color: var(--text-primary);
      transition: var(--theme-transition);
    }
    .app-main {
      flex: 1;
      background-color: var(--bg-page);
      transition: var(--theme-transition);
    }
  `]
})
export class AppComponent {
  laTrangAdmin = false;
  private revealObserver: IntersectionObserver | null = null;

  constructor(private router: Router, private themeService: ThemeService) {
    this.laTrangAdmin = this.router.url.startsWith('/admin') || this.router.url.startsWith('/staff');
    this.router.events.pipe(filter(e => e instanceof NavigationEnd)).subscribe(() => {
      this.laTrangAdmin = this.router.url.startsWith('/admin') || this.router.url.startsWith('/staff');
      this.khoiTaoScrollReveal();
    });
    setTimeout(() => this.khoiTaoScrollReveal(), 120);
  }

  private khoiTaoScrollReveal(): void {
    if (typeof window === 'undefined' || !('IntersectionObserver' in window)) return;
    setTimeout(() => {
      this.revealObserver?.disconnect();
      const els = document.querySelectorAll('.reveal-section:not(.is-visible)');
      if (!els.length) return;
      this.revealObserver = new IntersectionObserver(
        entries => {
          entries.forEach(entry => {
            if (entry.isIntersecting) {
              entry.target.classList.add('is-visible');
              this.revealObserver?.unobserve(entry.target);
            }
          });
        },
        { threshold: 0.08, rootMargin: '0px 0px -30px 0px' }
      );
      els.forEach(el => this.revealObserver?.observe(el));
    }, 60);
  }
}

bootstrapApplication(AppComponent, {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(
      routes,
      withInMemoryScrolling({ scrollPositionRestoration: 'top' }),
      withPreloading(PreloadAllModules)
    ),
    provideHttpClient()
  ]
});
