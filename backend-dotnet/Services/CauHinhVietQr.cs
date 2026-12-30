using System.Globalization;
using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    internal sealed record TaiKhoanVietQr(string MaNganHang, string TenNganHang, string SoTaiKhoan, string TenChuTaiKhoan, bool CheDoDemo)
    {
        public string TaoLienKet(decimal soTien, string noiDung) =>
            $"https://img.vietqr.io/image/{MaNganHang}-{SoTaiKhoan}-compact2.png?amount={soTien.ToString("0", CultureInfo.InvariantCulture)}" +
            $"&addInfo={Uri.EscapeDataString(noiDung)}&accountName={Uri.EscapeDataString(TenChuTaiKhoan)}";
    }

    internal static class CauHinhVietQr
    {
        public const string ThongBaoChuaCauHinh = "VietQR chưa có cấu hình nhận cọc hợp lệ. Vui lòng chọn thanh toán tại nhà hàng!";
        public const string ThongBaoSoTien = "Tiền cọc VietQR phải là số đồng nguyên và tối đa 13 chữ số. Vui lòng chọn thanh toán tại nhà hàng!";
        public const string ThongBaoThieuThongTinDon = "Đơn này chưa lưu thông tin tài khoản VietQR. Vui lòng liên hệ nhà hàng (0256 3823 4567) để được đối soát tiền cọc và giữ bàn.";

        public static bool SoTienHopLe(decimal soTien) => soTien >= 1m && soTien <= 9999999999999m && decimal.IsInteger(soTien);

        public static TaiKhoanVietQr? LayTaiKhoanDaLuu(DonDatBan don)
        {
            if (don.VietQrDemo is not bool demo || string.IsNullOrEmpty(don.VietQrMaNganHang) ||
                string.IsNullOrEmpty(don.VietQrSoTaiKhoan) || string.IsNullOrEmpty(don.VietQrTenChuTaiKhoan))
                return null;

            return new TaiKhoanVietQr(don.VietQrMaNganHang, don.VietQrTenNganHang ?? don.VietQrMaNganHang,
                don.VietQrSoTaiKhoan, don.VietQrTenChuTaiKhoan, demo);
        }

        public static TaiKhoanVietQr? LayTaiKhoan(IConfiguration configuration)
        {
            var vietQr = configuration.GetSection("VietQR");
            if (!bool.TryParse(vietQr["BatNhanCocThat"] ?? "false", out bool nhanCocThat)) return null;
            if (nhanCocThat && (!bool.TryParse(vietQr["TaiKhoanDaXacNhan"], out bool daXacNhan) || !daXacNhan)) return null;

            var thongTin = vietQr.GetSection(nhanCocThat ? "TaiKhoanNhan" : "Demo");
            string maNganHang = thongTin["MaNganHang"]?.Trim() ?? "";
            string soTaiKhoan = thongTin["SoTaiKhoan"]?.Trim() ?? "";
            string tenChuTaiKhoan = thongTin["TenChuTaiKhoan"]?.Trim() ?? "";
            if (maNganHang.Length == 0 || !maNganHang.All(char.IsAsciiLetterOrDigit) ||
                soTaiKhoan.Length is < 6 or > 19 || !soTaiKhoan.All(char.IsAsciiDigit) || tenChuTaiKhoan.Length == 0)
                return null;

            string tenNganHang = thongTin["TenNganHang"]?.Trim() ?? maNganHang;
            return new TaiKhoanVietQr(maNganHang, tenNganHang, soTaiKhoan, tenChuTaiKhoan, !nhanCocThat);
        }
    }
}
