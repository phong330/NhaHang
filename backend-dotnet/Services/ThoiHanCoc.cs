using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    internal static class ThoiHanCoc
    {
        public const int SoPhutGiuBan = 15;
        public const string ChoDoiSoat = "ChoDoiSoat";
        public const string HetHan = "HetHan";
        public const string ThongBaoHetHan = "Đơn đặt bàn đã hết hạn chờ cọc. Nếu đã chuyển khoản đúng hạn, vui lòng liên hệ nhà hàng để đối soát!";

        public static DateTime HanChuyenCoc(DonDatBan don) => don.NgayDat.AddMinutes(SoPhutGiuBan);

        public static DateTime? HanCoc(DonDatBan don) => HanCoc(don.TrangThai, don.TrangThaiCoc, don.TienCoc, don.NgayDat);

        public static DateTime? HanCoc(string trangThai, string trangThaiCoc, decimal tienCoc, DateTime ngayDat) =>
            trangThai == "ChoDuyet" && trangThaiCoc == "ChuaThanhToan" && tienCoc > 0
                ? ngayDat.AddMinutes(SoPhutGiuBan)
                : null;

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
            var mocNgayDat = hienTai.AddMinutes(-SoPhutGiuBan);
            return donDatBan.Where(d => d.TrangThai == "ChoDuyet" && d.TrangThaiCoc == "ChuaThanhToan" &&
                d.TienCoc > 0 && d.NgayDat <= mocNgayDat);
        }

        /// <summary>
        /// Đơn được xem là demo/chưa xác thực nếu gắn cờ VietQrDemo = true,
        /// hoặc là đơn cọc cũ trước khi nâng cấp (VietQrDemo IS NULL, TienCoc &gt; 0 và chưa lưu tài khoản nhận).
        /// </summary>
        public static bool LaDonDemo(DonDatBan don) =>
            don.VietQrDemo == true || (don.VietQrDemo == null && don.TienCoc > 0 && string.IsNullOrEmpty(don.VietQrSoTaiKhoan));

        /// <summary>
        /// Chỉ giữ các đơn nghiệp vụ thật: VietQrDemo = false, hoặc đơn cũ không yêu cầu cọc (TienCoc &lt;= 0).
        /// Loại bỏ cả đơn VietQrDemo = true lẫn đơn cọc cũ chưa phân loại (VietQrDemo IS NULL, TienCoc &gt; 0).
        /// </summary>
        public static IQueryable<DonDatBan> LocDonThat(IQueryable<DonDatBan> donDatBan) =>
            donDatBan.Where(d => d.VietQrDemo == false || (d.VietQrDemo == null && d.TienCoc <= 0));

        public static IQueryable<DonDatBan> LocDonDangGiuBan(IQueryable<DonDatBan> donDatBan, DateTime hienTai)
        {
            var donHetHan = TimDonHetHan(donDatBan, hienTai).Select(d => d.Id);
            return LocDonThat(donDatBan).Where(d => d.TrangThai != "DaHuy" &&
                d.TrangThai != "HoanThanh" && !donHetHan.Contains(d.Id));
        }
    }
}
