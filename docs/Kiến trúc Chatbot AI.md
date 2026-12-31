# Kiến trúc Chatbot AI — Nhà hàng Phương Nam

## 1. Tổng quan kiến trúc

Chatbot AI của **Nhà hàng Phương Nam** được tích hợp trực tiếp trên nền tảng hiện có (**Angular 21 + .NET 8 Web API + SQL Server**), tập trung vào 6 chức năng cốt lõi cho khách hàng:

1. Tư vấn món ăn nổi bật.
2. Gợi ý thực đơn theo số khách và ngân sách (kèm tổng tiền dự kiến).
3. Tìm kiếm món ăn theo sở thích và giá tiền.
4. Kiểm tra bàn trống theo ngày giờ và số khách (kèm thẻ bàn phù hợp & nút đặt bàn ngay).
5. Hướng dẫn đặt bàn, đặt cọc và thanh toán VietQR.
6. Giải đáp thông tin chung của nhà hàng (địa chỉ, giờ mở cửa, không gian, chính sách hủy/giữ bàn).

Hệ thống kết hợp 3 kỹ thuật:

1. **Hybrid RAG đọc từ file Word (`.docx`):** Tự động đọc file `docs/Kiến thức Chatbot Nhà hàng Phương Nam.docx`, chia đoạn (chunking) theo tiêu đề, tạo vector bằng **Gemini Embedding (`gemini-embedding-001`)** và chấm điểm kết hợp **Cosine Similarity (68%) + Keyword Score (32%)**, lấy **Top-3** đoạn liên quan nhất. Khi file Word được chỉnh sửa, hệ thống tự động nạp lại theo `LastWriteTimeUtc`.
2. **Gemini Function Calling:** Mô hình **`gemini-3.5-flash-lite`** chủ động gọi 4 hàm tra cứu chỉ đọc (`AsNoTracking`) trên SQL Server khi khách hỏi dữ liệu thực tế (món ăn, giá, combo theo ngân sách, bàn trống khung 2 tiếng).
3. **Streaming SSE (Server-Sent Events):** Phát câu trả lời theo thời gian thực qua `POST /api/Chatbot/hoi-stream`, hiển thị thẻ món ăn, tổng tiền dự kiến và thẻ bàn trống kèm nút chuyển thẳng sang `/dat-ban`.

```mermaid
flowchart LR
    U["Khách hàng (Angular Chatbot UI)"] -->|POST /api/Chatbot/hoi-stream| C["ChatbotController (.NET 8)"]
    C --> R["RagService (Intent + Hybrid RAG)"]
    W["WordKnowledgeLoader (.docx trong docs/)"] -->|Auto-reload + Chunking| R
    R --> E["GeminiService (gemini-embedding-001)"]
    R --> G["GeminiService (gemini-3.5-flash-lite + Tools)"]
    G -->|functionCall| T["ChatbotToolExecutor (4 hàm chỉ đọc)"]
    T -->|AsNoTracking Read-Only| DB[("SQL Server (MonAn, BanAn, DonDatBan)")]
    DB --> T --> G
    G -->|SSE streamGenerateContent| C -->|status / chunk / done + dishes + tables| U
```

---

## 2. Cấu trúc mã nguồn

### Kho kiến thức Word (`docs/`)
- `docs/Kiến thức Chatbot Nhà hàng Phương Nam.docx`: Chứa 6 mục kiến thức chính (giới thiệu nhà hàng, không gian 3 khu vực, quy trình đặt bàn 4 bước, chính sách đặt cọc VietQR & miễn cọc, quy định giữ bàn & hủy đơn, hướng dẫn dùng website). Có thể mở chỉnh sửa trực tiếp bằng Microsoft Word.

### Backend (`backend-dotnet`)
- `Services/WordKnowledgeLoader.cs`: Đọc file `.docx` chuẩn OpenXML bằng `ZipArchive` + `XDocument` ở chế độ `FileShare.ReadWrite` (không khóa file khi đang mở bằng Word) và chia chunk tự động theo tiêu đề.
- `Models/ChatbotDtos.cs`: Định nghĩa DTO hội thoại (`ChatbotRequestDto`), thẻ món ăn (`ChatbotDishCardDto`), thẻ bàn trống (`ChatbotTableCardDto`), ngữ cảnh đặt bàn (`ChatbotBookingContextDto`) và phản hồi (`ChatbotResponseDto` kèm `EstimatedTotal`).
- `Services/GeminiService.cs`:
  - Đọc API Key an toàn từ `.NET User Secrets` (`Gemini:ApiKey`) hoặc biến môi trường `GEMINI_API_KEY`.
  - Gửi khóa qua header `x-goog-api-key`, có tự động thử lại 1 lần khi gặp lỗi quá tải tạm thời `503`.
- `Services/ChatbotToolExecutor.cs`: Thực thi 4 hàm **Function Calling** chỉ đọc SQL Server:
  | Tên hàm | Mục đích | Dữ liệu trả kèm UI |
  |---|---|---|
  | `search_menu` | Tra cứu món theo từ khóa, danh mục, giá tối đa, món nổi bật | Danh sách `dishes` |
  | `get_menu_categories` | Tổng quan 6 danh mục món ăn và khoảng giá | Món nổi bật (`dishes`) |
  | `suggest_menu_by_budget` | Gợi ý thực đơn cân đối theo số khách, ngân sách và sở thích | Danh sách `dishes` + `estimatedTotal` |
  | `check_table_availability` | Kiểm tra bàn trống theo ngày, giờ, số khách, khu vực (khung 2 tiếng) | Tối đa 4 thẻ `tables` + `bookingContext` |
- `Services/RagService.cs`: Nhận diện ý định, nạp & cache embedding kho kiến thức Word (tự nạp lại khi file đổi), chấm điểm Hybrid RAG Top-3, giới hạn lịch sử 8 lượt gần nhất và dùng múi giờ Việt Nam (`LichDatBan.GioHienTai()`).
- `Controllers/ChatbotController.cs`: Cung cấp `GET /api/Chatbot/trang-thai`, `POST /api/Chatbot/hoi` và `POST /api/Chatbot/hoi-stream`.

### Frontend (`frontend-angular`)
- `src/app/services/chatbot.service.ts`: Gọi SSE streaming (`hoiTroLyStream`) và JSON chuẩn (`hoiTroLy`), khai báo đầy đủ kiểu dữ liệu cho món ăn, bàn ăn và tổng tiền dự kiến.
- `src/app/components/chatbot/chatbot.ts`, `chatbot.html`, `chatbot.css`:
  - Giao diện Đen – Vàng đồng bộ cả **Dark Mode** và **Light Mode**, gọn gàng, thân thiện với khách hàng (không hiển thị thông số kỹ thuật RAG, nguồn trích dẫn hay tên file Word).
  - Hiển thị thẻ món ăn (ảnh, tên, giá), thanh **Tổng dự kiến**, thẻ bàn trống (ảnh thật theo mã bàn `B01–B20`, khu vực, sức chứa, tiền cọc) cùng nút **Đặt bàn ngay** tự điền sẵn ngày/giờ/số khách/khu vực sang trang `/dat-ban`.
  - Ghi nhớ hội thoại trong phiên hiện tại qua `sessionStorage` và cho phép làm mới hội thoại bằng 1 nút bấm.

---

## 3. Bảo mật & Chống bịa đặt dữ liệu

1. **Bảo mật API Key:** Chỉ lưu tại `.NET User Secrets` hoặc biến môi trường trên máy chủ, không đưa vào Frontend hay Git.
2. **Chỉ đọc SQL Server:** Mọi hàm Function Calling đều cố định trong whitelist và dùng `AsNoTracking()`, không cho phép ghi/xóa dữ liệu hay tự tạo/xác nhận đơn.
3. **Không bịa dữ liệu:** Món ăn, giá tiền và bàn trống luôn lấy từ SQL Server; chính sách và thông tin nhà hàng lấy từ file Word chính thức trong `docs/`.

---

## 4. Cấu hình & Kiểm thử nhanh

1. Thiết lập API Key (1 lần):
   ```powershell
   cd D:\webCK\QuanLyNhaHang\backend-dotnet
   dotnet user-secrets set "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"
   ```
2. Khởi chạy Backend (`dotnet run`) và Frontend (`npm start`), sau đó kiểm thử 4 kịch bản chính:
   - *"Các món nổi bật của nhà hàng"* → hiển thị thẻ món ăn kèm ảnh & giá thực tế.
   - *"Gợi ý thực đơn 4 người tầm 800k"* → hiển thị thẻ món + thanh **Tổng dự kiến** + nút **Đặt bàn ngay**.
   - *"Ngày mai 19:00 còn bàn 4 người không?"* → hiển thị tối đa 4 thẻ bàn trống + nút **Đặt bàn ngay** tự điền sẵn sang `/dat-ban`.
   - *"Chính sách đặt bàn và đặt cọc"* → trả lời đúng theo file `docs/Kiến thức Chatbot Nhà hàng Phương Nam.docx`.
