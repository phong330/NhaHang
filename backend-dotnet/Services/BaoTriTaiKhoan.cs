using System.Data;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;

namespace RestaurantApi.Services;

internal static class BaoTriTaiKhoan
{
    public const string LenhNangCap = "--nang-cap-tai-khoan";
    private const string KhongCoMatKhau = "GOOGLE";
    private const string MatKhauMauCu = "123456";
    private static readonly string[] EmailMauCu = ["admin@nhahang.vn", "nhanvien@nhahang.vn", "an@gmail.com"];

    public static async Task NangCapAsync(AppDbContext db, IConfiguration config)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var taiKhoanCanKiemTra = await db.TaiKhoans
            .Where(t => (!t.MatKhauDaBam && EF.Functions.Collate(t.MatKhau, "Latin1_General_100_BIN2") != KhongCoMatKhau) ||
                EmailMauCu.Contains(t.Email.ToLower()))
            .ToListAsync();
        var boBam = new PasswordHasher<TaiKhoan>();
        var idBiKhoa = new List<int>();
        int soDaBam = 0;
        foreach (var taiKhoan in taiKhoanCanKiemTra)
        {
            if (EmailMauCu.Contains(taiKhoan.Email, StringComparer.OrdinalIgnoreCase) && ConDungMatKhauMau(taiKhoan, boBam))
            {
                taiKhoan.TrangThai = "BiKhoa";
                taiKhoan.MatKhau = KhongCoMatKhau;
                taiKhoan.MatKhauDaBam = false;
                idBiKhoa.Add(taiKhoan.Id);
            }
            else if (!taiKhoan.MatKhauDaBam && taiKhoan.MatKhau != KhongCoMatKhau)
            {
                taiKhoan.MatKhau = boBam.HashPassword(taiKhoan, taiKhoan.MatKhau.Trim(' '));
                taiKhoan.MatKhauDaBam = true;
                soDaBam++;
            }
        }

        bool coQuanTri = await db.TaiKhoans.AnyAsync(t => (t.VaiTro == "Admin" || t.VaiTro == "QuanLy") &&
            t.TrangThai == "HoatDong" && !idBiKhoa.Contains(t.Id));
        if (!coQuanTri)
        {
            var email = config["QuanTriKhoiTao:Email"]?.Trim().ToLowerInvariant();
            var matKhau = config["QuanTriKhoiTao:MatKhau"]?.Trim();
            if (email is null || email.Length > 100 || !MailAddress.TryCreate(email, out var diaChi) || diaChi.Address != email ||
                EmailMauCu.Contains(email) || matKhau is null || matKhau.Length < 12)
                throw new InvalidOperationException("Cần cấu hình email quản trị mới và mật khẩu riêng từ 12 ký tự trong QuanTriKhoiTao.");
            if (await db.TaiKhoans.AnyAsync(t => t.Email.ToLower() == email))
                throw new InvalidOperationException("Email quản trị khởi tạo đã tồn tại. Hãy dùng địa chỉ khác.");

            var quanTri = new TaiKhoan { HoTen = "Quản trị nhà hàng", Email = email, VaiTro = "Admin", MatKhauDaBam = true };
            quanTri.MatKhau = boBam.HashPassword(quanTri, matKhau);
            db.TaiKhoans.Add(quanTri);
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Console.WriteLine($"Đã băm {soDaBam} mật khẩu, vô hiệu hóa {idBiKhoa.Count} tài khoản còn dùng mật khẩu mẫu{(!coQuanTri ? " và tạo quản trị mới" : "")}.");
    }

    private static bool ConDungMatKhauMau(TaiKhoan taiKhoan, PasswordHasher<TaiKhoan> boBam)
    {
        if (!taiKhoan.MatKhauDaBam) return taiKhoan.MatKhau.Trim(' ') == MatKhauMauCu;
        try
        {
            return boBam.VerifyHashedPassword(taiKhoan, taiKhoan.MatKhau, MatKhauMauCu) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
