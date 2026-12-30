using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    internal static class ThoiHanCoc
    {
        public const int SoPhutGiuBan = 10;
        private const int SoPhutGiuBanCu = 15;
        public const string ChoDoiSoat = "ChoDoiSoat";
        public const string HetHan = "HetHan";
        public const string ThongBaoHetHan = "Đơn đặt bàn đã hết hạn chờ cọc. Nếu đã chuyển khoản đúng hạn, vui lòng liên hệ nhà hàng để đối soát!";

        public const string ThongBaoHanHuy = "Bạn chỉ có thể tự hủy trước giờ đến ít nhất 2 giờ. Vui lòng liên hệ nhà hàng để được hỗ trợ.";
        public const string ThongBaoChuaPhanLoai = "Đơn cọc cũ cần quản trị viên đối soát và phân loại trước khi xác nhận cọc.";

        public static DateTime HanChuyenCoc(DonDatBan don) => don.HanCocLuc ?? don.NgayDat.AddMinutes(SoPhutGiuBanCu);

        public static DateTime? HanCoc(DonDatBan don) => HanCoc(don.TrangThai, don.TrangThaiCoc, don.TienCoc, don.NgayDat, don.HanCocLuc);

        public static DateTime? HanCoc(string trangThai, string trangThaiCoc, decimal tienCoc, DateTime ngayDat, DateTime? hanDaLuu) =>
            tienCoc > 0 && trangThai is ("ChoDuyet" or "DaXacNhan") &&
            trangThaiCoc is ("ChuaThanhToan" or ChoDoiSoat)
                ? hanDaLuu ?? ngayDat.AddMinutes(SoPhutGiuBanCu)
                : null;

        public static DateTime HanTuHuy(DateTime ngayDen) => ngayDen.AddHours(-2);
        public static bool ConHanTuHuy(DateTime ngayDen, DateTime hienTai) => hienTai <= HanTuHuy(ngayDen);

        public static bool DaHetHan(DonDatBan don, DateTime hienTai) => HanCoc(don) <= hienTai;

        public static bool KhoiPhucSauHetHan(DonDatBan don, DateTime hienTai) =>
            (don.TrangThai == "DaHuy" && don.TrangThaiCoc == HetHan) || DaHetHan(don, hienTai);

        public static bool CanKiemTraGioChuyen(DonDatBan don, DateTime hienTai) =>
            KhoiPhucSauHetHan(don, hienTai) || (don.TrangThaiCoc == ChoDoiSoat && hienTai >= HanChuyenCoc(don));

        public static bool ChuyenDungHan(DonDatBan don, DateTime gioChuyen, DateTime hienTai)
        {
            // Sao kê có thể bỏ phần lẻ giây của ngày tạo đơn.
            var giayTaoDon = don.NgayDat.AddTicks(-(don.NgayDat.Ticks % TimeSpan.TicksPerSecond));
            return gioChuyen >= giayTaoDon && gioChuyen < HanChuyenCoc(don) && gioChuyen <= hienTai;
        }

        public static IQueryable<DonDatBan> TimDonHetHan(IQueryable<DonDatBan> donDatBan, DateTime hienTai)
        {
            // NgayDat được lưu theo giờ local của máy chủ.
            var mocNgayDatCu = hienTai.AddMinutes(-SoPhutGiuBanCu);
            return donDatBan.Where(d => d.TienCoc > 0 &&
                (d.TrangThai == "ChoDuyet" || d.TrangThai == "DaXacNhan") &&
                (d.TrangThaiCoc == "ChuaThanhToan" || d.TrangThaiCoc == ChoDoiSoat) &&
                (d.HanCocLuc <= hienTai || (d.HanCocLuc == null && d.NgayDat <= mocNgayDatCu)));
        }

        // Script cũ từng gắn cờ demo hàng loạt cho đơn thiếu tài khoản nhận.
        public static bool LaDonDemo(bool? demo, bool daPhanLoai, string? soTaiKhoan) =>
            demo == true && (daPhanLoai || !string.IsNullOrEmpty(soTaiKhoan));

        public static bool LaDonDemo(DonDatBan don) =>
            LaDonDemo(don.VietQrDemo, don.DaPhanLoaiCoc, don.VietQrSoTaiKhoan);

        public static bool CanPhanLoaiCoc(DonDatBan don) =>
            don.TienCoc > 0 && don.VietQrDemo != false && !LaDonDemo(don);

        public static IQueryable<DonDatBan> LocDonDemo(IQueryable<DonDatBan> donDatBan) =>
            donDatBan.Where(d => d.VietQrDemo == true &&
                (d.DaPhanLoaiCoc || !string.IsNullOrEmpty(d.VietQrSoTaiKhoan)));

        // Đơn cũ chưa rõ nguồn cọc vẫn hiện trong vận hành và giữ chỗ theo trạng thái của đơn.
        public static IQueryable<DonDatBan> LocDonVanHanh(IQueryable<DonDatBan> donDatBan) =>
            donDatBan.Where(d => d.VietQrDemo != true ||
                (!d.DaPhanLoaiCoc && string.IsNullOrEmpty(d.VietQrSoTaiKhoan)));

        public static IQueryable<DonDatBan> LocCocDaPhanLoaiThat(IQueryable<DonDatBan> donDatBan) =>
            donDatBan.Where(d => d.VietQrDemo == false);

        public static IQueryable<DonDatBan> LocDonDangGiuBan(IQueryable<DonDatBan> donDatBan, DateTime hienTai)
        {
            var donHetHan = TimDonHetHan(donDatBan, hienTai).Select(d => d.Id);
            return LocDonVanHanh(donDatBan).Where(d => d.TrangThai != "DaHuy" &&
                d.TrangThai != "HoanThanh" && !donHetHan.Contains(d.Id));
        }
    }
}
