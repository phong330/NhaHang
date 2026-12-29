import { Component, ElementRef, ViewChild, ChangeDetectorRef, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ChatbotService, ChatHistoryMessage, ChatbotDishCard } from '../../services/chatbot.service';
import { ANH_DU_PHONG_LOCAL, layAnhMonLocal } from '../../services/mon-an-hinh-anh.helper';

export interface UiChatMessage {
  role: 'user' | 'model';
  text: string;
  time: string;
  isError?: boolean;
  isStreaming?: boolean;
  errorCode?: string | null;
  dishes?: ChatbotDishCard[];
  sources?: string[];
  toolsCalled?: string[];
}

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

  anhMon(dish: ChatbotDishCard): string {
    return layAnhMonLocal(dish);
  }

  goiYNhanh: string[] = [
    'Gợi ý thực đơn cho 4 người ngân sách 800k',
    'Tối nay 19:00 còn bàn cho 4 người không?',
    'Các món hải sản nổi bật của nhà hàng',
    'Hướng dẫn đặt bàn và đặt cọc VietQR'
  ];

  danhSachTinNhan: UiChatMessage[] = [this.taoTinChao()];

  constructor(
    private chatbotService: ChatbotService,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnDestroy(): void {
    this.streamController?.abort();
  }

  private taoTinChao(): UiChatMessage {
    return {
      role: 'model',
      text: 'Xin chào! Tôi là **Trợ lý AI Nhà hàng Phương Nam**.\nTôi có thể giúp bạn tra cứu món ăn & giá thực tế, gợi ý thực đơn theo ngân sách/số khách, kiểm tra bàn trống theo ngày giờ và hướng dẫn đặt bàn / đặt cọc VietQR. Bạn cần hỗ trợ gì ạ?',
      time: this.layGioHienTai()
    };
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
    this.goiYNhanh = [
      'Gợi ý thực đơn cho 4 người ngân sách 800k',
      'Tối nay 19:00 còn bàn cho 4 người không?',
      'Các món hải sản nổi bật của nhà hàng',
      'Hướng dẫn đặt bàn và đặt cọc VietQR'
    ];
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

  formatGia(gia: number): string {
    return (gia || 0).toLocaleString('vi-VN') + 'đ';
  }

  onDishImgError(event: Event): void {
    const img = event.target as HTMLImageElement | null;
    if (img && img.src !== this.fallbackDishImg) {
      img.src = this.fallbackDishImg;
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

    this.noiDungNhap = '';
    this.tinNhanCuoiLoi = '';
    this.dangTai = true;
    this.trangThaiXuLy = 'Đang phân tích câu hỏi...';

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
        if (res.sources && res.sources.length > 0) {
          botMsg.sources = res.sources;
        }
        if (res.toolsCalled && res.toolsCalled.length > 0) {
          botMsg.toolsCalled = res.toolsCalled;
        }
        if (res.suggestions && res.suggestions.length > 0) {
          this.goiYNhanh = res.suggestions;
        }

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
