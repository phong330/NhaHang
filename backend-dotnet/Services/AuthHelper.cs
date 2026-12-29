using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    /// <summary>
    /// Xác thực và phân quyền từ SQL Server dựa trên X-User-Id (không tin X-User-Role giả mạo từ client).
    /// Lưu cache trong HttpContext.Items suốt vòng đời 1 request để tránh truy vấn lặp lại.
    /// </summary>
    public static class AuthHelper
    {
        private const string CachedUserKey = "__VerifiedAuthUser";
        private const string CachedCheckedKey = "__VerifiedAuthChecked";

        public static TaiKhoan? LayTaiKhoanXacThuc(HttpRequest request)
        {
            var items = request.HttpContext.Items;
            if (items.ContainsKey(CachedCheckedKey))
            {
                return items[CachedUserKey] as TaiKhoan;
            }

            items[CachedCheckedKey] = true;

            int userId = LayUserIdHeader(request);
            if (userId <= 0)
            {
                items[CachedUserKey] = null;
                return null;
            }

            var db = request.HttpContext.RequestServices.GetService<AppDbContext>();
            if (db == null)
            {
                items[CachedUserKey] = null;
                return null;
            }

            var user = db.TaiKhoans.AsNoTracking().FirstOrDefault(t => t.Id == userId);
            if (user == null || string.Equals(user.TrangThai, "BiKhoa", StringComparison.OrdinalIgnoreCase))
            {
                items[CachedUserKey] = null;
                return null;
            }

            items[CachedUserKey] = user;
            return user;
        }

        private static int LayUserIdHeader(HttpRequest request)
        {
            return request.Headers.TryGetValue("X-User-Id", out var id) && int.TryParse(id, out var userId) ? userId : 0;
        }

        public static string LayVaiTro(HttpRequest request)
        {
            var user = LayTaiKhoanXacThuc(request);
            return user?.VaiTro ?? "";
        }

        public static int LayUserId(HttpRequest request)
        {
            var user = LayTaiKhoanXacThuc(request);
            return user?.Id ?? 0;
        }

        public static bool LaAdmin(HttpRequest request)
        {
            var r = LayVaiTro(request);
            return r is "Admin" or "QuanLy";
        }

        public static bool LaStaff(HttpRequest request)
        {
            var r = LayVaiTro(request);
            return r is "Admin" or "QuanLy" or "Staff" or "NhanVien";
        }

        public static bool LaCustomer(HttpRequest request)
        {
            var r = LayVaiTro(request);
            return r is "Customer" or "KhachHang";
        }

        public static bool LaQuanLy(HttpRequest request) => LaAdmin(request);
        public static bool LaNhanVien(HttpRequest request) => LaStaff(request);
        public static bool DaDangNhap(HttpRequest request) => LayTaiKhoanXacThuc(request) != null;
    }
}
