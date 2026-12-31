import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_BASE_URL } from './api.config';

export interface ChatHistoryMessage {
  role: 'user' | 'model';
  text: string;
}

export interface ChatbotRequest {
  message: string;
  history: ChatHistoryMessage[];
}

export interface ChatbotDishCard {
  id: number;
  tenMon: string;
  danhMuc: string;
  danhMucTen: string;
  gia: number;
  hinh: string;
  moTa: string;
  noiBat: boolean;
  conHang: boolean;
}

export interface ChatbotTableCard {
  id: number;
  maBan: string;
  tenBan: string;
  loai: string;
  khuVucTen: string;
  sucChua: number;
  tienCoc: number;
  hinh: string;
  moTa: string;
}

export interface ChatbotBookingContext {
  ngay?: string;
  gio?: string;
  soNguoi?: number;
  khuVuc?: string;
}

export interface ChatbotResponse {
  reply: string;
  intent?: string;
  dishes?: ChatbotDishCard[];
  tables?: ChatbotTableCard[];
  bookingContext?: ChatbotBookingContext | null;
  estimatedTotal?: number | null;
  sources?: string[];
  toolsCalled?: string[];
  suggestions?: string[];
  usedLiveDatabase?: boolean;
  usedHybridRag?: boolean;
  errorCode?: string | null;
}

export interface ChatbotStreamCallbacks {
  onStatus?: (statusText: string) => void;
  onChunk?: (deltaText: string) => void;
  onDone?: (response: ChatbotResponse) => void;
  onError?: (errorMsg: string, errorCode?: string | null) => void;
}

@Injectable({ providedIn: 'root' })
export class ChatbotService {
  private readonly apiUrl = `${API_BASE_URL}/Chatbot`;

  constructor(private http: HttpClient) {}

  hoiTroLy(message: string, history: ChatHistoryMessage[]): Observable<ChatbotResponse> {
    const payload: ChatbotRequest = { message, history };
    return this.http.post<ChatbotResponse>(`${this.apiUrl}/hoi`, payload);
  }

  /**
   * Gọi API Streaming SSE (/api/Chatbot/hoi-stream) bằng fetch + ReadableStream.
   * Trả về AbortController để có thể hủy khi người dùng tạo cuộc trò chuyện mới.
   */
  hoiTroLyStream(
    message: string,
    history: ChatHistoryMessage[],
    callbacks: ChatbotStreamCallbacks
  ): AbortController {
    const controller = new AbortController();
    const payload: ChatbotRequest = { message, history };

    fetch(`${this.apiUrl}/hoi-stream`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'Accept': 'text/event-stream'
      },
      body: JSON.stringify(payload),
      signal: controller.signal
    })
      .then(async res => {
        if (!res.ok || !res.body) {
          throw new Error(`HTTP_${res.status}`);
        }

        const reader = res.body.getReader();
        const decoder = new TextDecoder('utf-8');
        let buffer = '';
        let receivedDoneOrError = false;

        while (true) {
          const { value, done } = await reader.read();
          if (done) break;

          buffer += decoder.decode(value, { stream: true });
          const blocks = buffer.split(/\r?\n\r?\n/);
          buffer = blocks.pop() || '';

          for (const block of blocks) {
            if (!block.trim()) continue;
            let eventName = 'message';
            const dataLines: string[] = [];

            for (const line of block.split(/\r?\n/)) {
              if (line.startsWith('event:')) {
                eventName = line.slice(6).trim();
              } else if (line.startsWith('data:')) {
                dataLines.push(line.slice(5).trim());
              }
            }

            if (dataLines.length === 0) continue;
            const rawJson = dataLines.join('\n');

            try {
              const parsed = JSON.parse(rawJson);
              if (eventName === 'status') {
                callbacks.onStatus?.(parsed.message || '');
              } else if (eventName === 'chunk') {
                callbacks.onChunk?.(parsed.text || '');
              } else if (eventName === 'done') {
                receivedDoneOrError = true;
                callbacks.onDone?.(parsed as ChatbotResponse);
              } else if (eventName === 'error') {
                receivedDoneOrError = true;
                callbacks.onError?.(
                  parsed.reply || 'Đã xảy ra lỗi khi xử lý câu hỏi.',
                  parsed.errorCode || 'STREAM_ERROR'
                );
              }
            } catch {
              // Bỏ qua block JSON lỗi nếu có
            }
          }
        }

        if (!receivedDoneOrError) {
          callbacks.onDone?.({ reply: '' });
        }
      })
      .catch(err => {
        if (err?.name === 'AbortError') return;
        callbacks.onError?.(
          'Không thể kết nối tới máy chủ Backend (localhost:5000). Vui lòng kiểm tra Backend đang chạy.',
          'NETWORK_ERROR'
        );
      });

    return controller;
  }

  kiemTraTrangThai(): Observable<{
    sanSang: boolean;
    chatModel: string;
    embeddingModel: string;
    ragEnabled: boolean;
    hybridRag?: boolean;
    functionCalling?: boolean;
    streaming?: boolean;
  }> {
    return this.http.get<{
      sanSang: boolean;
      chatModel: string;
      embeddingModel: string;
      ragEnabled: boolean;
      hybridRag?: boolean;
      functionCalling?: boolean;
      streaming?: boolean;
    }>(`${this.apiUrl}/trang-thai`);
  }
}
