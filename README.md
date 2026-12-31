# Hệ Thống Quản Lý & Đặt Bàn Nhà Hàng Phương Nam

Ứng dụng web quản lý và đặt bàn trực tuyến cho **Nhà hàng Phương Nam**, hỗ trợ đầy đủ quy trình đặt bàn, xem thực đơn, thanh toán đặt cọc qua VietQR, quản lý vận hành và trợ lý AI tư vấn khách hàng.

---

## 1. Công Nghệ Sử Dụng

- **Frontend:** Angular 21 (Standalone Components), hỗ trợ giao diện Sáng / Tối (Dark & Light Mode) và tương thích đa thiết bị.
- **Backend:** ASP.NET Core Web API (.NET 8.0), Entity Framework Core.
- **Cơ sở dữ liệu:** Microsoft SQL Server (`NhaHangDB`).
- **Tích hợp:** Đăng nhập Google OAuth, thanh toán đặt cọc VietQR, Trợ lý AI Chatbot (Gemini API).

---

## 2. Chức Năng Chính

- **Khách hàng:** Xem trang chủ và thực đơn, đặt bàn trực tuyến theo 4 bước (chọn thời gian, chọn bàn, đặt món trước, xác nhận & cọc), xem lịch sử đặt bàn, trò chuyện với trợ lý AI tư vấn món ăn & kiểm tra bàn trống.
- **Nhân viên (Staff):** Theo dõi đơn đặt bàn, duyệt đơn, đối soát cọc và cập nhật trạng thái phục vụ bàn ăn.
- **Quản trị viên (Admin):** Quản lý thực đơn, bàn ăn, đơn đặt bàn, tài khoản và xem thống kê doanh thu.

---

## 3. Cấu Trúc Thư Mục

```text
QuanLyNhaHang/
├── frontend-angular/     # Mã nguồn giao diện Angular
├── backend-dotnet/       # Mã nguồn API ASP.NET Core (.NET 8)
├── database/             # Các file SQL khởi tạo và cập nhật cơ sở dữ liệu
├── docs/                 # Tài liệu đồ án và kho kiến thức Chatbot
└── README.md             # Giới thiệu và hướng dẫn chạy dự án
```

---

## 4. Hướng Dẫn Chạy Dự Án (Local)

### 4.1. Cơ sở dữ liệu
- Mở SQL Server Management Studio (SSMS) và chạy file khởi tạo trong thư mục `database/` để tạo CSDL `NhaHangDB`.

### 4.2. Khởi chạy
- **Cách 1 (VS Code):** Nhấn `Ctrl + Shift + B` để chạy đồng thời Backend và Frontend.
- **Cách 2 (Terminal):**
  ```powershell
  # Chạy Backend (.NET 8) -> http://localhost:5000
  cd backend-dotnet
  dotnet run

  # Chạy Frontend (Angular) -> http://localhost:4200
  cd frontend-angular
  npm start
  ```

### 4.3. Cấu hình cơ bản
- Chuỗi kết nối SQL Server cấu hình trong `backend-dotnet/appsettings.json`.
- Các khóa riêng tư (Gemini API Key, Google OAuth, tài khoản VietQR) cấu hình qua `.NET User Secrets` hoặc `appsettings.Development.json` (không đẩy lên Git).
