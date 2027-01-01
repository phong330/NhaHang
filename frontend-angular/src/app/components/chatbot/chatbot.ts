import { Component, ElementRef, ViewChild, ChangeDetectorRef, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import {
  ChatbotService,
  ChatHistoryMessage,
  ChatbotDishCard,
  ChatbotTableCard,
  ChatbotBookingContext
} from '../../services/chatbot.service';
import { ANH_DU_PHONG_LOCAL, layAnhMonLocal } from '../../services/mon-an-hinh-anh.helper';
import { layAnhBanLocal, tenKhuVucChuan } from '../../services/ban-hinh-anh.helper';

export interface UiChatMessage {
  role: 'user' | 'model';
  text: string;
  time: string;
  isError?: boolean;
  isStreaming?: boolean;
  errorCode?: string | null;
  dishes?: ChatbotDishCard[];
  tables?: ChatbotTableCard[];
  bookingContext?: ChatbotBookingContext | null;
  estimatedTotal?: number | null;
}

const CHATBOT_SESSION_KEY = 'phuongnam_chatbot_session_v1';

export interface WelcomeQuickCard {
  id: 'menu' | 'combo' | 'table' | 'policy';
  title: string;
  subtitle: string;
  prompt: string;
}

const WELCOME_CARDS: WelcomeQuickCard[] = [
  {
    id: 'menu',
    title: 'Món đặc sắc',
    subtitle: '',
    prompt: 'Các món nổi bật của nhà hàng'
  },
  {
    id: 'combo',
    title: 'Gợi ý thực đơn',
    subtitle: '',
    prompt: 'Gợi ý thực đơn 4 người tầm 800k'
  },
  {
    id: 'table',
    title: 'Kiểm tra bàn trống',
    subtitle: '',
    prompt: 'Tối nay 19:00 còn bàn cho 4 người không?'
  },
  {
    id: 'policy',
    title: 'Hướng dẫn đặt bàn',
    subtitle: '',
    prompt: 'Chính sách đặt bàn và đặt cọc'
  }
];

const DEFAULT_SUGGESTIONS: string[] = [
  'Món nổi bật',
  'Gợi ý menu 4 người 800k',
  'Bàn trống tối nay 19:00'
];

@Component({
  selector: 'app-chatbot',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './chatbot.html',
  styleUrls: ['./chatbot.css']
})
export class ChatbotComponent implements OnDestroy {
  @ViewChild('messagesContainer') messagesContainer?: ElementRef<HTMLElement>;

  dangMo = false;
  dangTai = false;
  trangThaiXuLy = '';
  noiDungNhap = '';
  tinNhanCuoiLoi = '';

  private streamController: AbortController | null = null;

  readonly fallbackDishImg = ANH_DU_PHONG_LOCAL;
  readonly fallbackTableImg = '/images/tables/b01.jpg';

  anhMon(dish: ChatbotDishCard): string {
    return layAnhMonLocal(dish);
  }

  anhBan(table: ChatbotTableCard): string {
    return layAnhBanLocal(table);
  }

  tenKhuVucNgan(table: ChatbotTableCard): string {
    return tenKhuVucChuan(table.loai);
  }

  get welcomeCards(): WelcomeQuickCard[] {
    const quaGioToi = new Date().getHours() >= 18;
    return WELCOME_CARDS.map(card =>
      card.id === 'table'
        ? {
            ...card,
            prompt: quaGioToi
              ? 'Ngày mai 19:00 còn bàn cho 4 người không?'
              : 'Tối nay 19:00 còn bàn cho 4 người không?'
          }
        : card
    );
  }
  goiYNhanh: string[] = [...DEFAULT_SUGGESTIONS];

  danhSachTinNhan: UiChatMessage[] = [this.taoTinChao()];

  get laTrangThaiChao(): boolean {
    return this.danhSachTinNhan.length === 1 && !this.dangTai;
  }

  constructor(
    private chatbotService: ChatbotService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {
    this.khoiPhucPhienChat();
  }

  ngOnDestroy(): void {
    this.streamController?.abort();
  }

  private taoTinChao(): UiChatMessage {
    return {
      role: 'model',
      text: 'Chào bạn đến với **Nhà hàng Phương Nam**.\nMình có thể tư vấn món ngon, gợi ý thực đơn theo ngân sách hoặc kiểm tra bàn trống giúp bạn ngay nhé!',
      time: this.layGioHienTai()
    };
  }

  private khoiPhucPhienChat(): void {
    try {
      const raw = sessionStorage.getItem(CHATBOT_SESSION_KEY);
      if (!raw) return;
      const parsed = JSON.parse(raw);
      if (Array.isArray(parsed?.messages) && parsed.messages.length > 0) {
        const clean = parsed.messages
          .filter((m: UiChatMessage) => m && !m.isStreaming && typeof m.text === 'string' && m.text.trim().length > 0)
          .slice(-30);
        if (clean.length > 0) {
          this.danhSachTinNhan = clean;
        }
      }
      if (Array.isArray(parsed?.suggestions) && parsed.suggestions.length > 0) {
        this.goiYNhanh = parsed.suggestions.slice(0, 3);
      }
    } catch {
      // Bỏ qua lỗi đọc sessionStorage
    }
  }

  private luuPhienChat(): void {
    try {
      const messages = this.danhSachTinNhan
        .filter(m => !m.isStreaming && m.text.trim().length > 0)
        .slice(-30);
      sessionStorage.setItem(
        CHATBOT_SESSION_KEY,
        JSON.stringify({ messages, suggestions: this.goiYNhanh })
      );
    } catch {
      // Bỏ qua lỗi ghi sessionStorage
    }
  }

  private layGioHienTai(): string {
    const now = new Date();
    return `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}`;
  }

  batTatKhungChat(): void {
    this.dangMo = !this.dangMo;
    if (this.dangMo) {
      this.cuonXuongCuoi();
    }
  }

  xoaLichSuChat(): void {
    this.streamController?.abort();
    this.streamController = null;
    this.dangTai = false;
    this.trangThaiXuLy = '';
    this.danhSachTinNhan = [this.taoTinChao()];
    this.tinNhanCuoiLoi = '';
    this.goiYNhanh = [...DEFAULT_SUGGESTIONS];
    try {
      sessionStorage.removeItem(CHATBOT_SESSION_KEY);
    } catch { }
    this.cdr.detectChanges();
    this.cuonXuongCuoi();
  }

  chonGoiY(text: string): void {
    if (this.dangTai) return;
    this.noiDungNhap = text;
    this.guiTinNhan();
  }

  thuLai(): void {
    if (!this.tinNhanCuoiLoi || this.dangTai) return;
    this.noiDungNhap = this.tinNhanCuoiLoi;
    this.tinNhanCuoiLoi = '';
    this.guiTinNhan();
  }

  xemThucDon(): void {
    this.router.navigate(['/thuc-don']);
    if (window.innerWidth <= 640) {
      this.dangMo = false;
    }
  }

  datBanNgay(table?: ChatbotTableCard, ctx?: ChatbotBookingContext | null): void {
    const queryParams: Record<string, string | number> = {};
    if (ctx?.ngay) queryParams['ngay'] = ctx.ngay;
    if (ctx?.gio) queryParams['gio'] = ctx.gio;
    if (ctx?.soNguoi && ctx.soNguoi > 0) queryParams['soNguoi'] = ctx.soNguoi;
    if (table?.id && table.id > 0) {
      queryParams['banId'] = table.id;
    }
    if (table?.loai) {
      queryParams['khuVuc'] = table.loai;
    } else if (ctx?.khuVuc && ctx.khuVuc !== 'TatCa') {
      queryParams['khuVuc'] = ctx.khuVuc;
    }

    this.router.navigate(['/dat-ban'], { queryParams });
    if (window.innerWidth <= 640) {
      this.dangMo = false;
    }
  }

  tongTienDuKien(msg: UiChatMessage): number {
    if (msg.estimatedTotal && msg.estimatedTotal > 0) {
      return msg.estimatedTotal;
    }
    return 0;
  }

  formatGia(gia: number): string {
    return (gia || 0).toLocaleString('vi-VN') + 'đ';
  }

  onDishImgError(event: Event): void {
    const img = event.target as HTMLImageElement | null;
    if (img && img.src !== this.fallbackDishImg) {
      img.src = this.fallbackDishImg;
    }
  }

  onTableImgError(event: Event): void {
    const img = event.target as HTMLImageElement | null;
    if (img && img.src !== this.fallbackTableImg) {
      img.src = this.fallbackTableImg;
    }
  }

  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.guiTinNhan();
    }
  }

  guiTinNhan(): void {
    const text = this.noiDungNhap.trim();
    if (!text || this.dangTai) return;

    // Thu thập lịch sử hội thoại nhiều lượt (bỏ lời chào đầu và tin lỗi)
    const history: ChatHistoryMessage[] = this.danhSachTinNhan
      .slice(1)
      .filter(m => !m.isError && !m.isStreaming && m.text.trim().length > 0)
      .slice(-8)
      .map(m => ({ role: m.role, text: m.text }));

    this.danhSachTinNhan.push({
      role: 'user',
      text,
      time: this.layGioHienTai()
    });
    this.luuPhienChat();

    this.noiDungNhap = '';
    this.tinNhanCuoiLoi = '';
    this.dangTai = true;
    this.trangThaiXuLy = 'Đang tìm thông tin phù hợp...';

    // Tạo tin nhắn bot rỗng để nhận nội dung streaming theo thời gian thực
    const botMsg: UiChatMessage = {
      role: 'model',
      text: '',
      time: this.layGioHienTai(),
      isStreaming: true
    };
    this.danhSachTinNhan.push(botMsg);
    this.cdr.detectChanges();
    this.cuonXuongCuoi();

    this.streamController = this.chatbotService.hoiTroLyStream(text, history, {
      onStatus: statusText => {
        if (statusText) {
          this.trangThaiXuLy = statusText;
          this.cdr.detectChanges();
        }
      },
      onChunk: delta => {
        this.trangThaiXuLy = '';
        botMsg.text += delta;
        this.cdr.detectChanges();
        this.cuonXuongCuoi();
      },
      onDone: res => {
        this.dangTai = false;
        this.trangThaiXuLy = '';
        this.streamController = null;
        botMsg.isStreaming = false;
        botMsg.time = this.layGioHienTai();

        if (!botMsg.text.trim() && res.reply) {
          botMsg.text = res.reply;
        }
        if (!botMsg.text.trim()) {
          botMsg.text = 'Xin lỗi, tôi chưa nhận được nội dung phản hồi.';
        }

        if (res.dishes && res.dishes.length > 0) {
          botMsg.dishes = res.dishes;
        }
        if (res.tables && res.tables.length > 0) {
          botMsg.tables = res.tables;
        }
        if (res.bookingContext) {
          botMsg.bookingContext = res.bookingContext;
        }
        if (res.estimatedTotal && res.estimatedTotal > 0) {
          botMsg.estimatedTotal = res.estimatedTotal;
        }
        if (res.suggestions && res.suggestions.length > 0) {
          const normLast = text.toLowerCase();
          this.goiYNhanh = res.suggestions
            .filter(s => s.toLowerCase() !== normLast)
            .slice(0, 3);
        }

        this.luuPhienChat();
        this.cdr.detectChanges();
        this.cuonXuongCuoi();
      },
      onError: (errorMsg, errorCode) => {
        this.dangTai = false;
        this.trangThaiXuLy = '';
        this.streamController = null;
        this.tinNhanCuoiLoi = text;

        botMsg.isStreaming = false;
        botMsg.isError = true;
        botMsg.errorCode = errorCode || 'ERROR';
        botMsg.text = errorMsg;
        botMsg.time = this.layGioHienTai();

        this.luuPhienChat();
        this.cdr.detectChanges();
        this.cuonXuongCuoi();
      }
    });
  }

  dinhDangNoiDung(raw: string): string {
    const escaped = (raw || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');

    return escaped
      .replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')
      .replace(/\*(.+?)\*/g, '<em>$1</em>')
      .replace(/\n/g, '<br>');
  }

  private cuonXuongCuoi(): void {
    setTimeout(() => {
      const el = this.messagesContainer?.nativeElement;
      if (el) {
        el.scrollTop = el.scrollHeight;
      }
    }, 25);
  }
}
