import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

export type ThemeMode = 'light' | 'dark';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly STORAGE_KEY = 'nhahang_theme';
  private readonly darkModeSubject = new BehaviorSubject<boolean>(true);

  readonly isDark$ = this.darkModeSubject.asObservable();

  constructor() {
    this.initTheme();
  }

  get isDark(): boolean {
    return this.darkModeSubject.value;
  }

  get currentTheme(): ThemeMode {
    return this.isDark ? 'dark' : 'light';
  }

  private initTheme(): void {
    let saved: string | null = null;
    try {
      saved = localStorage.getItem(this.STORAGE_KEY);
    } catch {
      saved = null;
    }
    // Mặc định chế độ tối theo phong cách fine dining đen vàng
    this.applyTheme(saved !== 'light', false);
  }

  toggleTheme(): void {
    this.setTheme(!this.isDark);
  }

  setTheme(isDark: boolean): void {
    this.applyTheme(isDark, true);
  }

  private applyTheme(isDark: boolean, persist: boolean): void {
    this.darkModeSubject.next(isDark);
    const mode: ThemeMode = isDark ? 'dark' : 'light';

    if (typeof document !== 'undefined') {
      const root = document.documentElement;
      root.setAttribute('data-theme', mode);
      root.classList.toggle('dark', isDark);
      root.style.colorScheme = mode;
      root.style.backgroundColor = isDark ? '#0E0D0B' : '#F7F3EA';
      if (document.body) {
        document.body.classList.toggle('dark', isDark);
      }
    }

    if (persist) {
      try {
        localStorage.setItem(this.STORAGE_KEY, mode);
      } catch {
        // Bỏ qua nếu trình duyệt chặn localStorage
      }
    }
  }
}
