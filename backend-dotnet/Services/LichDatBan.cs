using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    internal static class LichDatBan
    {
        public static DateTime GioHienTai() => DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;

        public static string? KiemTraGioDat(DateTime ngayDen, DateTime hienTai)
        {
            if (ngayDen.Date < hienTai.Date)
                return "Không thể đặt bàn cho ngày trong quá khứ! Vui lòng chọn từ hôm nay trở đi.";

            int phutTrongNgay = ngayDen.Hour * 60 + ngayDen.Minute;
            bool trongCaTrua = phutTrongNgay >= 10 * 60 && phutTrongNgay <= 13 * 60 + 30;
            bool trongCaToi = phutTrongNgay >= 17 * 60 && phutTrongNgay <= 20 * 60 + 30;
            if ((!trongCaTrua && !trongCaToi) || ngayDen.TimeOfDay.Ticks % TimeSpan.FromMinutes(30).Ticks != 0)
                return "Vui lòng chọn lượt cách nhau 30 phút trong ca trưa 10:00–13:30 hoặc ca tối 17:00–20:30!";

            if (ngayDen <= hienTai.AddMinutes(15))
                return "Vui lòng đặt trước giờ đến hơn 15 phút theo giờ Việt Nam!";

            return null;
        }

        public static IQueryable<DonDatBan> TimDonTrungLich(IQueryable<DonDatBan> donDatBan, DateTime ngayDen, DateTime thoiDiemKiemTraCoc)
        {
            var gioKetThuc = ngayDen.AddHours(2);
            return ThoiHanCoc.LocDonDangGiuBan(donDatBan, thoiDiemKiemTraCoc)
                .Where(d => d.NgayDen < gioKetThuc && d.NgayDen.AddHours(2) > ngayDen);
        }

        public static IQueryable<BanAn> TimBanTrong(AppDbContext db, DateTime ngayDen, DateTime hienTai, int soNguoi)
        {
            var banDaDatIds = TimDonTrungLich(db.DonDatBans, ngayDen, DateTime.Now).Select(d => d.BanAnId);

            return LoaiBanDangPhucVu(db, db.BanAns.AsNoTracking(), ngayDen, hienTai)
                .Where(b => b.SucChua >= soNguoi && b.TrangThai != "BaoDuong" && !banDaDatIds.Contains(b.Id));
        }

        public static IQueryable<BanAn> LoaiBanDangPhucVu(AppDbContext db, IQueryable<BanAn> banAn, DateTime ngayDen, DateTime hienTai)
        {
            if (ngayDen.Date != hienTai.Date) return banAn;
            var dangPhucVu = BanDangPhucVuHomNay(db, hienTai);
            return banAn.Where(b => !dangPhucVu.Any(x => x.Id == b.Id));
        }

        public static IQueryable<DonDatBan> DonDangPhucVu(IQueryable<DonDatBan> don, DateTime homNay) =>
            ThoiHanCoc.LocDonVanHanh(don).Where(d => d.TrangThai == "DangAn" &&
                (d.BatDauPhucVuLuc ?? d.NgayDen) >= homNay);

        public static IQueryable<BanAn> BanDangPhucVuHomNay(AppDbContext db, DateTime hienTai)
        {
            var homNay = hienTai.Date;
            var dangAn = DonDangPhucVu(db.DonDatBans, homNay);
            var donCu = ThoiHanCoc.LocDonVanHanh(db.DonDatBans).Where(d => d.TrangThai == "DangAn" &&
                (d.BatDauPhucVuLuc ?? d.NgayDen) < homNay);
            return db.BanAns.Where(b => dangAn.Any(d => d.BanAnId == b.Id) ||
                (b.TrangThai == "DangPhucVu" &&
                    (b.BatDauPhucVuLuc >= homNay ||
                     (b.BatDauPhucVuLuc == null && !donCu.Any(d => d.BanAnId == b.Id)))));
        }

        public static IQueryable<DonDatBan> DonGiuBanHienTai(AppDbContext db, DateTime hienTai, DateTime thoiDiemKiemTraCoc)
        {
            var homNay = hienTai.Date;
            return ThoiHanCoc.LocDonDangGiuBan(db.DonDatBans, thoiDiemKiemTraCoc)
                .Where(d => d.TrangThai != "DangAn" || (d.BatDauPhucVuLuc ?? d.NgayDen) >= homNay);
        }
    }
}
