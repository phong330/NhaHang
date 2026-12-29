# Kiến trúc Chatbot AI — Nhà hàng Phương Nam

## 1. Tổng quan kiến trúc

Chatbot AI của website **Nhà hàng Phương Nam** được xây dựng trực tiếp trên nền tảng hiện có (**Angular + .NET 8 Web API + SQL Server**), không cần cài thêm framework trung gian phức tạp. Hệ thống kết hợp 3 kỹ thuật cốt lõi:

1. **Hybrid RAG (Retrieval-Augmented Generation):** Kết hợp tìm kiếm ngữ nghĩa (**Gemini Embedding `gemini-embedding-001` + Cosine Similarity**) và tìm kiếm từ khóa (**Unigram/Bigram + ưu tiên tiêu đề**), chọn **Top-3** đoạn tri thức liên quan nhất.
2. **Gemini Function Calling:** Cho phép mô hình **Gemini Flash (`gemini-3.5-flash-lite`)** chủ động quyết định gọi các hàm tra cứu SQL Server chỉ đọc (`AsNoTracking`) khi khách hỏi về món ăn, giá tiền, danh mục, gợi ý thực đơn theo ngân sách hoặc kiểm tra bàn trống theo khung 2 tiếng.
3. **Streaming SSE (Server-Sent Events):** Trả lời từng đoạn chữ theo thời gian thực qua `POST /api/Chatbot/hoi-stream`, hiển thị trạng thái đang tra cứu và kèm theo **thẻ món ăn trực quan** (hình ảnh, tên, giá, nút xem thực đơn).

```mermaid
flowchart LR
    U["Khách hàng (Angular Chatbot UI)"] -->|POST /api/Chatbot/hoi-stream| C["ChatbotController (.NET 8)"]
    C --> R["RagService (Intent + Hybrid RAG)"]
    R --> E["GeminiService (gemini-embedding-001)"]
    R --> G["GeminiService (gemini-3.5-flash-lite + Tools)"]
    G -->|functionCall| T["ChatbotToolExecutor (4 hàm chỉ đọc)"]
    T -->|AsNoTracking Read-Only| DB[("SQL Server (MonAn, BanAn, DonDatBan)")]
    DB --> T --> G
    G -->|SSE streamGenerateContent| C -->|status / chunk / done + dishes| U
```

---

## 2. Cấu trúc mã nguồn

### Backend (`backend-dotnet`)
- `Models/ChatbotDtos.cs`: Định nghĩa DTO hội thoại nhiều lượt (`ChatHistoryMessageDto`, `ChatbotRequestDto`), thẻ món ăn (`ChatbotDishCardDto`) và phản hồi (`ChatbotResponseDto`).
- `Services/GeminiService.cs`:
  - Đọc API Key an toàn từ `.NET User Secrets` (`Gemini:ApiKey`) hoặc biến môi trường `GEMINI_API_KEY`.
  - Gửi API Key qua HTTP header `x-goog-api-key` (không lộ trên URL/log).
  - Hỗ trợ `CreateEmbeddingAsync`, `GenerateTurnWithToolsAsync` (Function Calling) và `StreamGenerateChatAsync` (`streamGenerateContent?alt=sse`).
  - Xử lý lỗi chuẩn: `429 QUOTA_EXCEEDED`, `503 MISSING_API_KEY / INVALID_API_KEY`, `504 TIMEOUT`, `502 UPSTREAM_ERROR`.
- `Services/ChatbotToolExecutor.cs`: Khai báo và thực thi 4 hàm **Function Calling** chỉ đọc SQL Server:
  | Tên hàm | Mục đích | Bảng SQL Server |
  |---|---|---|
  | `search_menu` | Tra cứu món theo từ khóa, danh mục, giá tối đa, món nổi bật | `MonAn` |
  | `get_menu_categories` | Thống kê 6 danh mục món ăn, số lượng món và khoảng giá | `MonAn` |
  | `suggest_menu_by_budget` | Gợi ý combo cân đối theo số khách, tổng ngân sách (VNĐ) và sở thích | `MonAn` |
  | `check_table_availability` | Kiểm tra bàn trống theo ngày, giờ, số khách, khu vực (đúng logic khung 2 tiếng) | `BanAn`, `DonDatBan` |
- `Services/RagService.cs`:
  - Tự động nhận diện ý định (`DetectIntent`: `menu_search`, `budget_combo`, `table_availability`, `booking_guide`, `general_info`).
  - **Hybrid RAG Scoring:** `score = 0.68 * CosineSimilarity(queryVec, chunkVec) + 0.32 * KeywordScore(query, chunk)`, lấy **Top-3** chunks.
  - **Tối ưu cache & quota:** Cache vector embedding kho tri thức tĩnh (`_cachedChunks`) và cache query embedding (`_queryEmbeddingCache`, tối đa 200 mục) để giảm tối đa số lần gọi Gemini Embedding API.
  - Giới hạn lịch sử hội thoại 8 lượt gần nhất (800 ký tự/lượt) và tối đa 2 vòng gọi hàm/lượt để tiết kiệm token trên gói miễn phí.
- `Controllers/ChatbotController.cs`:
  - `GET /api/Chatbot/trang-thai`: Kiểm tra trạng thái cấu hình và các tính năng đang bật.
  - `POST /api/Chatbot/hoi`: Endpoint JSON chuẩn.
  - `POST /api/Chatbot/hoi-stream`: Endpoint Streaming SSE (`event: status`, `event: chunk`, `event: done`, `event: error`).

### Frontend (`frontend-angular`)
- `src/app/services/chatbot.service.ts`: Cung cấp `hoiTroLyStream()` (dùng `fetch` + `ReadableStream` phân tích SSE) và `hoiTroLy()`.
- `src/app/components/chatbot/chatbot.ts`, `chatbot.html`, `chatbot.css`:
  - Widget nổi góc dưới phải ở giao diện Khách hàng (`!laTrangAdmin`).
  - Hiển thị streaming theo thời gian thực, trạng thái tra cứu, **thẻ món ăn có ảnh + tên + giá + nút Xem thực đơn**, chip gợi ý nhanh, nút tạo cuộc trò chuyện mới, nút thử lại khi lỗi.
  - Đồng bộ hoàn toàn Light Mode và Dark Mode, responsive cho desktop và mobile.

---

## 3. Nguyên tắc bảo mật & an toàn dữ liệu

1. **Bảo mật API Key:** Chỉ lưu trong `.NET User Secrets` (`UserSecretsId: nha-hang-phuong-nam-api-secrets`) hoặc biến môi trường `GEMINI_API_KEY`; tuyệt đối không đưa vào Frontend, `appsettings.json` hoặc GitHub.
2. **Truy vấn SQL chỉ đọc:** Toàn bộ hàm Function Calling đều nằm trong danh sách whitelist cố định và dùng EF Core `AsNoTracking()`. AI không thể sinh SQL tùy ý, không thể thêm/sửa/xóa dữ liệu, không thể tự đặt bàn hay xác nhận thanh toán.
3. **Không gửi PII không cần thiết:** Không gửi email, số điện thoại, mật khẩu, JWT hay thông tin tài khoản người dùng sang Gemini.
4. **Chống bịa đặt thông tin (Anti-Hallucination):** `system_instruction` bắt buộc mô hình chỉ trả lời dựa trên dữ liệu trả về từ Function Calling và Hybrid RAG.

---

## 4. Hướng dẫn cấu hình & chạy local

1. **Thiết lập Gemini API Key trong User Secrets (chạy 1 lần):**
   ```powershell
   cd d:\webCK\QuanLyNhaHang\backend-dotnet
   dotnet user-secrets set "Gemini:ApiKey" "YOUR_GEMINI_API_KEY"
   ```
2. **Chạy Backend (.NET 8):**
   ```powershell
   cd d:\webCK\QuanLyNhaHang\backend-dotnet
   dotnet run
   ```
3. **Chạy Frontend (Angular):**
   ```powershell
   cd d:\webCK\QuanLyNhaHang\frontend-angular
   npm start
   ```

---

## 5. Hướng dẫn kiểm thử thực tế

| # | Kịch bản kiểm thử | Câu hỏi mẫu | Kết quả mong đợi |
|---|---|---|---|
| 1 | Kiểm tra trạng thái API | `GET http://localhost:5000/api/Chatbot/trang-thai` | Trả về `sanSang: true`, `hybridRag: true`, `functionCalling: true`, `streaming: true` |
| 2 | Function Calling: Tra cứu thực đơn | *"Nhà hàng có những món hải sản nào nổi bật?"* | Gọi `search_menu`, trả lời đúng giá trong SQL Server và hiển thị **thẻ món ăn có ảnh + giá + nút Xem thực đơn** |
| 3 | Function Calling: Gợi ý theo ngân sách | *"Gợi ý thực đơn cho 4 người ngân sách 800k, thích hải sản"* | Gọi `suggest_menu_by_budget`, tổng tiền combo <= 800.000đ, hiển thị thẻ các món gợi ý |
| 4 | Function Calling: Kiểm tra bàn trống | *"Tối mai 19:00 còn bàn trống cho 4 người không?"* | Gọi `check_table_availability`, trả về đúng danh sách bàn trống khung 2 tiếng kèm tiền cọc thực tế |
| 5 | Hybrid RAG: Chính sách & hướng dẫn | *"Hướng dẫn đặt bàn và đặt cọc VietQR"* | Truy xuất Top-3 chunk RAG, trả lời trực tiếp 4 bước đặt bàn & VietQR mà không cần gọi SQL |
| 6 | Multi-turn Conversation | Lượt 1: *"Gợi ý món cho 4 người 800k"* → Lượt 2: *"Nếu đổi sang món chay thì sao?"* | Ghi nhớ ngữ cảnh 4 người / 800k và gợi ý lại bằng món chay trong SQL Server |
| 7 | Giao diện & Dark Mode | Chuyển chế độ Sáng/Tối, thu nhỏ mobile, bấm nút tạo hội thoại mới | Không vỡ bố cục, màu sắc hài hòa, lịch sử reset sạch sẽ |
| 8 | Xử lý lỗi / Hết quota | Tắt Backend hoặc mô phỏng 429 | Hiển thị thông báo lỗi tiếng Việt thân thiện kèm nút **Thử lại** |
