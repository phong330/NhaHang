# Hệ Thống Quản Lý Và Đặt Bàn Nhà Hàng Trực Tuyến (Phương Nam Restaurant)

Hệ thống quản lý và đặt bàn nhà hàng trực tuyến hoàn chỉnh với Backend ASP.NET Core .NET 8 và Frontend Angular 21 Standalone Components.

---

## 🛠️ Công Nghệ Sử Dụng

- **Backend**: ASP.NET Core Web API (.NET 8.0)
- **Database**: Microsoft SQL Server + Entity Framework Core 8 + Raw SQL (cho xác thực tài khoản)
- **Frontend**: Angular 21 (Standalone Components, Reactive Forms, Router Guards)
- **Styling**: Tailwind CSS + Custom CSS (Tông màu chủ đạo: Đỏ trầm `#8B0000` & Vàng Gold `#D4AF37`)
- **Thanh toán & Tích hợp**:
  - Chuyển khoản ngân hàng qua mã **VietQR**
  - Thanh toán trực tiếp tại quầy
  - Đăng nhập tài khoản nhanh bằng **Google OAuth**

### Cấu hình VietQR

Bản mặc định dùng tài khoản mẫu trong `VietQR:Demo` để quét thử thông tin ngay trên giao diện. Dừng trước bước xác nhận chuyển tiền khi xem mã demo.
Đơn VietQR demo xuất hiện trong lịch sử của người tạo và không giữ bàn hay ghi nhận doanh thu. Các đơn mới lưu tài khoản nhận và chế độ VietQR tại thời điểm đặt. Đối với đơn cũ chưa lưu thông tin này, nhà hàng đối soát cọc theo sao kê.

Để nhận cọc thật, cấu hình `VietQR:TaiKhoanNhan` với `MaNganHang`, `TenNganHang`, `SoTaiKhoan` và `TenChuTaiKhoan`. Sau khi xác minh tài khoản nhận của nhà hàng, đặt cả `VietQR:BatNhanCocThat` và `VietQR:TaiKhoanDaXacNhan` thành `true`. Các thiết lập có thể cấp qua biến môi trường, ví dụ `VietQR__TaiKhoanNhan__SoTaiKhoan`. Khi cấu hình nhận cọc thật chưa hợp lệ, khách vẫn có thể chọn thanh toán tại nhà hàng.

---

## 📂 Cấu Trúc Dự Án

```
QuanLyNhaHang/
├── frontend-angular/             # Dự án Angular 21 Standalone
│   ├── src/
│   │   ├── app/
│   │   │   ├── components/          # thanh-dieu-huong, chan-trang
│   │   │   ├── pages/
│   │   │   │   ├── trangchu/            # Trang giới thiệu, món nổi bật, đặt bàn nhanh
│   │   │   │   ├── thuc-don/            # Danh sách món theo phân loại
│   │   │   │   ├── dat-ban/             # Quy trình đặt bàn 4 bước + thanh toán
│   │   │   │   ├── lich-su-dat-ban/     # Xem lịch sử đơn, trạng thái, hủy đơn
│   │   │   │   ├── dangnhap/            # Đăng nhập / Đăng ký / Google Sign-In
│   │   │   │   ├── thanh-toan-ket-qua/  # Thông báo kết quả đặt cọc / thanh toán
│   │   │   │   └── admin/               # Quản trị (Dashboard, Đặt bàn, Bàn, Món, User)
│   │   │   ├── guards/                  # admin.guard.ts, dangnhap.guard.ts
│   │   │   ├── models/                  # Interface TypeScript
│   │   │   └── services/                # AuthService, BanService, MonAnService, DatBanService, ThanhToanService
│   │   └── styles.css                   # Định kiểu giao diện toàn cục
│   └── package.json
│
├── backend-dotnet/               # Dự án ASP.NET Core Web API (.NET 8)
│   ├── Controllers/
│   │   ├── TaiKhoanController.cs    # Đăng nhập, đăng ký, Google OAuth
│   │   ├── BanAnController.cs       # Quản lý bàn, kiểm tra bàn trống theo giờ
│   │   ├── MonAnController.cs       # Quản lý thực đơn món ăn
│   │   ├── DonDatBanController.cs   # Tạo đơn đặt bàn, cập nhật trạng thái, thống kê
│   │   └── ThanhToanController.cs   # Xử lý thanh toán cọc, sinh mã QR VietQR
│   ├── Models/                      # TaiKhoan, BanAn, MonAn, DonDatBan, ChiTietDatMon
│   ├── Data/AppDbContext.cs         # EF Core DbContext
│   ├── Services/AuthHelper.cs       # Tiện ích xác thực & phân quyền
│   ├── appsettings.json             # Cấu hình chuỗi kết nối CSDL, Google OAuth
│   └── Program.cs                   # Cấu hình DI, CORS, Port 5000
│
├── docs/                         # Tài liệu & báo cáo đồ án
│   ├── Bao_Cao_Do_An_Nha_Hang_Phuong_Nam.docx
│   └── Bao_Cao_Do_An_Nha_Hang_Phuong_Nam.pdf
│
├── database/                     # Script SQL & dữ liệu cơ sở dữ liệu
│   ├── NhaHangDB.sql                # Script khởi tạo CSDL và nạp dữ liệu mẫu
│   ├── CapNhat_ThucDon_BanAn.sql    # Script cập nhật dữ liệu thực đơn & bàn ăn
│   ├── CapNhat_Hinh_BanAn.sql       # Script cập nhật hình ảnh bàn ăn
│   └── all_monan.txt                # Dữ liệu danh sách món ăn
│
├── .gitignore                    # Cấu hình bỏ qua file build/dependencies của Git
└── README.md                     # Hướng dẫn chạy hệ thống
```

---

## 🚀 Hướng Dẫn Cài Đặt & Khởi Chạy

### 1. Khởi tạo Cơ sở dữ liệu SQL Server

Với CSDL đang sử dụng, chạy `database/CapNhat_YeuCauDatBan_VietQR.sql` trước khi khởi động phiên bản mới. Script này bổ sung cột và bảng yêu cầu đặt bàn, có thể chạy lại và giữ dữ liệu hiện có.

Chỉ dùng các bước sau để khởi tạo CSDL mẫu. Script khởi tạo xóa các bảng cũ nếu đã tồn tại.

1. Mở **SQL Server Management Studio (SSMS)**.
2. Mở file [database/NhaHangDB.sql](file:///D:/webCK/QuanLyNhaHang/database/NhaHangDB.sql).
3. Nhấn **Execute (F5)** để tạo CSDL `NhaHangDB` và nạp dữ liệu mẫu.

### 2. Khởi chạy dự án

#### Cách 1: Khởi chạy 1 thao tác bằng VS Code (Khuyên dùng)
- Nhấn tổ hợp phím **`Ctrl + Shift + B`** trong VS Code: Hệ thống tự động khởi chạy đồng thời cả Backend (.NET 8) và Frontend (Angular) trên 2 terminal riêng biệt.

#### Cách 2: Khởi chạy thủ công qua Terminal
- **Backend (.NET 8)**:
  ```powershell
  cd D:\webCK\QuanLyNhaHang\backend-dotnet
  dotnet run
  ```
  *Backend API chạy tại: **`http://localhost:5000`***

- **Frontend (Angular)**:
  ```powershell
  cd D:\webCK\QuanLyNhaHang\frontend-angular
  npm start
  ```
  *Truy cập website tại: **`http://localhost:4200`***

---

## 👤 Tài Khoản Mẫu Trải Nghiệm

| Vai trò | Email | Mật khẩu | Quyền hạn |
| :--- | :--- | :--- | :--- |
| **Quản lý (Admin)** | `admin@nhahang.vn` | `123456` | Toàn quyền quản trị Dashboard, bàn ăn, thực đơn, duyệt đơn, xem tài khoản |
| **Nhân viên (Staff)** | `nhanvien@nhahang.vn` | `123456` | Xem sơ đồ bàn, đổi trạng thái bàn, duyệt đơn đặt bàn, phục vụ |
| **Khách hàng (Customer)** | `an@gmail.com` | `123456` | Đặt bàn trực tuyến 4 bước, chọn món trước, xem lịch sử đặt bàn |

*(Khách hàng cũng có thể tự tạo tài khoản mới ngay trên giao diện Đăng ký hoặc Đăng nhập bằng Google)*.
