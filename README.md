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
Đơn mới giữ chỗ chờ cọc trong 10 phút. Đơn cũ dùng thời hạn đã áp dụng khi tạo. Quản trị viên phân loại từng đơn cọc cũ từ trang quản lý đơn sau khi đối chiếu chứng từ.

Để nhận cọc thật, cấu hình `VietQR:TaiKhoanNhan` với `MaNganHang`, `TenNganHang`, `SoTaiKhoan` và `TenChuTaiKhoan`. Sau khi xác minh tài khoản nhận của nhà hàng, đặt cả `VietQR:BatNhanCocThat` và `VietQR:TaiKhoanDaXacNhan` thành `true`. Các thiết lập có thể cấp qua biến môi trường, ví dụ `VietQR__TaiKhoanNhan__SoTaiKhoan`. Khi cấu hình nhận cọc thật chưa hợp lệ, khách vẫn có thể chọn thanh toán tại nhà hàng.

### Cấu hình Google Sign-In

Bật theo từng địa chỉ web bằng `Authentication:Google:ClientId` và danh sách `Authentication:Google:AllowedOrigins`. Mỗi địa chỉ phải khớp với origin đã đăng ký trong OAuth client của môi trường. Khi chưa cấu hình, giao diện đăng nhập hướng khách đến email.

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
│   ├── CapNhat_YeuCauDatBan_VietQR.sql # Script bổ sung cột/bảng VietQR, yêu cầu đặt bàn
│   └── CapNhat_KetQuaQA.sql         # Script bổ sung cột mật khẩu băm, hạn cọc, ngày phục vụ
│
├── .gitignore                    # Cấu hình bỏ qua file build/dependencies của Git
└── README.md                     # Hướng dẫn chạy hệ thống
```

---

## 🚀 Hướng Dẫn Cài Đặt & Khởi Chạy

### 1. Khởi tạo Cơ sở dữ liệu SQL Server

Với CSDL đang sử dụng, chạy lần lượt `database/CapNhat_YeuCauDatBan_VietQR.sql` và `database/CapNhat_KetQuaQA.sql` trước khi khởi động phiên bản mới. Hai script chỉ bổ sung cấu trúc, có thể chạy lại và giữ dữ liệu hiện có. Sau đó chạy lệnh nâng cấp tài khoản bên dưới để băm mật khẩu cũ và vô hiệu hóa các tài khoản còn dùng mật khẩu mẫu đã công bố.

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

## Khởi tạo và nâng cấp tài khoản

Script cài mới chỉ tạo một tài khoản bị khóa để liên kết dữ liệu đặt bàn mẫu. Từ thư mục `backend-dotnet`, sau khi kiểm tra chuỗi kết nối đúng CSDL, chạy lệnh sau trong thời gian bảo trì với web đã dừng. Lệnh cập nhật CSDL và thoát, không mở web.

```powershell
dotnet run -- --nang-cap-tai-khoan
```

Nếu chưa có quản trị hoạt động với thông tin đăng nhập riêng, đặt `QuanTriKhoiTao:Email` và `QuanTriKhoiTao:MatKhau` qua User Secrets trong môi trường Development hoặc biến môi trường `QuanTriKhoiTao__Email` và `QuanTriKhoiTao__MatKhau`. Dùng email mới chưa có trong CSDL và mật khẩu riêng ít nhất 12 ký tự. Có thể gỡ cấu hình này sau khi lệnh thành công. Lệnh giữ ID và lịch sử của các tài khoản mẫu đã khóa. Sau đó quản trị có thể tạo tài khoản nhân viên, khách hàng đăng ký bằng email hoặc Google nếu đã cấu hình.

### Cấu hình đường dẫn kết quả VNPay

`VnPay:ReturnUrl` trỏ đến `api/ThanhToan/vnpay-return` của Backend. Đặt thêm `VnPay:FrontendBaseUrl` nếu Angular chạy ở địa chỉ khác Backend, chẳng hạn `http://localhost:4200` khi dùng `ng serve`. Với website do Backend phục vụ, đường dẫn kết quả mặc định nằm trên cùng website. Nếu thiếu cấu hình VNPay, ứng dụng hiển thị giao dịch giả lập và giữ nguyên trạng thái cọc.
