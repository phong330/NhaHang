using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class DonDatBanController : ControllerBase
    {
        private static readonly HashSet<string> TrangThaiHopLe = new(StringComparer.Ordinal)
        {
            "ChoDuyet", "DaXacNhan", "DangAn", "HoanThanh", "DaHuy"
        };

        private static readonly HashSet<string> TrangThaiCocHopLe = new(StringComparer.Ordinal)
        {
            "ChuaThanhToan", "DaThanhToan", "KhongCanCoc"
        };

        private readonly AppDbContext _db;
        private readonly IConfiguration _cfg;
        public DonDatBanController(AppDbContext db, IConfiguration cfg) { _db = db; _cfg = cfg; }

        // GET /api/DonDatBan - Tất cả đơn (Staff/Admin)
        [HttpGet]
        public async Task<IActionResult> LayTatCa([FromQuery] string? ngay)
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới có quyền xem tất cả đơn đặt bàn!" });

            var q = ThoiHanCoc.LocDonVanHanh(_db.DonDatBans);
            if (!string.IsNullOrEmpty(ngay) && DateTime.TryParse(ngay, out var dt))
                q = q.Where(d => d.NgayDen.Date == dt.Date);

            var dsRaw = await q.OrderByDescending(d => d.Id)
                .Join(_db.TaiKhoans, d => d.TaiKhoanId, tk => tk.Id,
                    (d, tk) => new { d, hoTenKhach = tk.HoTen, emailKhach = tk.Email, sdtKhach = tk.SoDienThoai })
                .Join(_db.BanAns, x => x.d.BanAnId, b => b.Id,
                    (x, b) => new {
                        x.d.Id, x.d.MaDatBan, x.hoTenKhach, x.emailKhach, x.sdtKhach,
                        banAnId = x.d.BanAnId,
                        tenBan = b.TenBan, loaiBan = b.Loai,
                        ngayDen = x.d.NgayDen.ToString("dd/MM/yyyy HH:mm"),
                        x.d.SoNguoi, x.d.GhiChu, x.d.TrangThai,
                        x.d.TienCoc, x.d.TrangThaiCoc, x.d.HanCocLuc, x.d.VietQrDemo,
                        ngayDatRaw = x.d.NgayDat,
                        ngayDat = x.d.NgayDat.ToString("dd/MM/yyyy HH:mm")
                    })
                .ToListAsync();

            var hienTai = DateTime.Now;
            var ds = dsRaw.Select(x =>
            {
                bool hetHan = ThoiHanCoc.HanCoc(x.TrangThai, x.TrangThaiCoc, x.TienCoc, x.ngayDatRaw, x.HanCocLuc) <= hienTai;
                return new {
                    x.Id, x.MaDatBan, x.hoTenKhach, x.emailKhach, x.sdtKhach,
                    x.banAnId, x.tenBan, x.loaiBan, x.ngayDen,
                    x.SoNguoi, x.GhiChu,
                    trangThai = hetHan ? "DaHuy" : x.TrangThai,
                    x.TienCoc, canPhanLoaiCoc = x.TienCoc > 0 && x.VietQrDemo != false,
                    trangThaiCoc = hetHan ? ThoiHanCoc.HetHan : x.TrangThaiCoc,
                    x.ngayDat
                };
            });
            return Ok(ds);
        }

        // GET /api/DonDatBan/tai-khoan/5
        [HttpGet("tai-khoan/{taiKhoanId}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> LayTheoTaiKhoan(int taiKhoanId)
        {
            if (!AuthHelper.LaStaff(Request))
            {
                var currentUserId = AuthHelper.LayUserId(Request);
                if (currentUserId == 0 || currentUserId != taiKhoanId)
                    return StatusCode(403, new { thongBao = "Bạn chỉ có thể xem lịch sử đặt bàn của chính mình!" });
            }

            var donRaw = await _db.DonDatBans
                .Where(d => d.TaiKhoanId == taiKhoanId)
                .OrderByDescending(d => d.Id)
                .Join(_db.BanAns, d => d.BanAnId, b => b.Id,
                    (d, b) => new {
                        d.Id, d.MaDatBan, d.BanAnId,
                        tenBan = b.TenBan, loaiBan = b.Loai, sucChua = b.SucChua,
                        ngayDen = d.NgayDen.ToString("dd/MM/yyyy HH:mm"),
                        d.SoNguoi, d.GhiChu, d.TrangThai, d.TienCoc, d.TrangThaiCoc, d.NgayDat, d.HanCocLuc,
                        ngayDenRaw = d.NgayDen, d.DaPhanLoaiCoc,
                        d.VietQrDemo, d.VietQrMaNganHang, d.VietQrSoTaiKhoan, d.VietQrTenChuTaiKhoan
                    })
                .ToListAsync();

            var donIds = donRaw.Select(x => x.Id).ToList();
            var monTheoDon = await _db.ChiTietDatMons
                .Where(c => donIds.Contains(c.DonDatBanId))
                .GroupBy(c => c.DonDatBanId)
                .Select(g => new {
                    donId = g.Key,
                    soMon = g.Count(),
                    tongTienMon = g.Sum(x => x.SoLuong * x.DonGia)
                })
                .ToDictionaryAsync(x => x.donId);

            var hienTai = DateTime.Now;
            var gioNhaHang = LichDatBan.GioHienTai();
            var ds = donRaw.Select(x =>
            {
                var hanCoc = ThoiHanCoc.HanCoc(x.TrangThai, x.TrangThaiCoc, x.TienCoc, x.NgayDat, x.HanCocLuc);
                bool hetHan = hanCoc <= hienTai;
                bool demo = ThoiHanCoc.LaDonDemo(x.VietQrDemo, x.DaPhanLoaiCoc, x.VietQrSoTaiKhoan);
                bool donChoHuy = !hetHan && x.TrangThai == "ChoDuyet" && x.TrangThaiCoc is not ("DaThanhToan" or ThoiHanCoc.ChoDoiSoat);
                var hanHuy = ThoiHanCoc.HanTuHuy(x.ngayDenRaw);
                bool coThongTinVietQr = x.VietQrDemo != null &&
                    !string.IsNullOrEmpty(x.VietQrMaNganHang) &&
                    !string.IsNullOrEmpty(x.VietQrSoTaiKhoan) &&
                    !string.IsNullOrEmpty(x.VietQrTenChuTaiKhoan);
                return new {
                    x.Id, x.MaDatBan, x.BanAnId, x.tenBan, x.loaiBan, x.sucChua,
                    x.ngayDen, x.SoNguoi, x.GhiChu, x.TienCoc,
                    cheDoVietQrDemo = demo,
                    coThongTinVietQr,
                    coTheHuy = donChoHuy && (demo || ThoiHanCoc.ConHanTuHuy(x.ngayDenRaw, gioNhaHang)),
                    conLaiHuyMs = donChoHuy && !demo && gioNhaHang <= hanHuy ? (long?)(hanHuy - gioNhaHang).TotalMilliseconds : null,
                    trangThai = hetHan ? "DaHuy" : x.TrangThai,
                    trangThaiCoc = hetHan ? ThoiHanCoc.HetHan : x.TrangThaiCoc,
                    conLaiCocMs = hanCoc.HasValue && !hetHan ? (long?)(hanCoc.Value - hienTai).TotalMilliseconds : null,
                    soMonDatTruoc = monTheoDon.TryGetValue(x.Id, out var m) ? m.soMon : 0,
                    tongTienMon = monTheoDon.TryGetValue(x.Id, out var m2) ? m2.tongTienMon : 0m
                };
            });

            return Ok(ds);
        }

        // GET /api/DonDatBan/5/chi-tiet
        [HttpGet("{id}/chi-tiet")]
        public async Task<IActionResult> LayChiTiet(int id)
        {
            var don = await _db.DonDatBans.FindAsync(id);
            if (don == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });

            if (!AuthHelper.LaStaff(Request))
            {
                var currentUserId = AuthHelper.LayUserId(Request);
                if (currentUserId == 0 || currentUserId != don.TaiKhoanId)
                    return StatusCode(403, new { thongBao = "Bạn không có quyền xem chi tiết đơn đặt bàn của khách khác!" });
            }

            var ban = await _db.BanAns.FindAsync(don.BanAnId);
            var khach = await _db.TaiKhoans.FindAsync(don.TaiKhoanId);
            var monDat = await _db.ChiTietDatMons
                .Where(c => c.DonDatBanId == id)
                .Join(_db.MonAns, c => c.MonAnId, m => m.Id,
                    (c, m) => new { m.TenMon, m.DanhMuc, c.SoLuong, c.DonGia, thanhTien = c.SoLuong * c.DonGia })
                .ToListAsync();

            var tongTienMon = monDat.Sum(m => m.thanhTien);
            bool hetHan = ThoiHanCoc.DaHetHan(don, DateTime.Now);
            return Ok(new {
                don.Id, don.MaDatBan,
                hoTenKhach = khach?.HoTen, emailKhach = khach?.Email, sdtKhach = khach?.SoDienThoai,
                banAnId = don.BanAnId,
                tenBan = ban?.TenBan, loaiBan = ban?.Loai, sucChua = ban?.SucChua,
                ngayDen = don.NgayDen.ToString("dd/MM/yyyy HH:mm"),
                don.SoNguoi, don.GhiChu, don.TienCoc, cheDoVietQrDemo = ThoiHanCoc.LaDonDemo(don),
                canPhanLoaiCoc = ThoiHanCoc.CanPhanLoaiCoc(don),
                coThongTinVietQr = CauHinhVietQr.LayTaiKhoanDaLuu(don) != null,
                trangThai = hetHan ? "DaHuy" : don.TrangThai,
                trangThaiCoc = hetHan ? ThoiHanCoc.HetHan : don.TrangThaiCoc,
                danhSachMon = monDat,
                tongTienMon,
                tongDuKien = don.TienCoc + tongTienMon
            });
        }

        // POST /api/DonDatBan/tinh-tam-tinh - Backend tính giá, tạm tính món và tiền cọc chuẩn xác từ DB
        [HttpPost("tinh-tam-tinh")]
        public async Task<IActionResult> TinhTamTinh([FromBody] TinhTamTinhDto dto)
        {
            if (!AuthHelper.DaDangNhap(Request))
                return StatusCode(401, new { thongBao = "Vui lòng đăng nhập để tính tạm tính đặt bàn!" });

            if (dto.BanAnId <= 0)
                return BadRequest(new { thongBao = "Chưa chọn bàn ăn!" });

            var ban = await _db.BanAns.AsNoTracking().FirstOrDefaultAsync(b => b.Id == dto.BanAnId);
            if (ban == null)
                return NotFound(new { thongBao = "Không tìm thấy bàn ăn!" });

            bool coDatMon = dto.DanhSachMon != null && dto.DanhSachMon.Any(x => x.MonAnId > 0 && x.SoLuong > 0);
            var (batBuocCoc, lyDoBatBuocCoc) = KiemTraBatBuocCoc(ban, dto.SoNguoi, coDatMon);
            bool dungQr = batBuocCoc || string.Equals(dto.PhuongThucThanhToan, "qr", StringComparison.OrdinalIgnoreCase);
            decimal tienCoc = dungQr ? ban.TienCoc : 0m;
            var taiKhoanVietQr = tienCoc > 0 ? CauHinhVietQr.LayTaiKhoan(_cfg) : null;
            var loiVietQr = KiemTraCocVietQr(tienCoc, taiKhoanVietQr);
            if (loiVietQr != null) return BadRequest(new { thongBao = loiVietQr });

            var chiTietMon = new List<object>();
            decimal tongTienMon = 0m;

            if (dto.DanhSachMon != null && dto.DanhSachMon.Count > 0)
            {
                var monGop = dto.DanhSachMon
                    .Where(x => x.MonAnId > 0 && x.SoLuong > 0)
                    .GroupBy(x => x.MonAnId)
                    .Select(g => new { MonAnId = g.Key, SoLuong = g.Sum(x => (long)x.SoLuong) })
                    .ToList();

                if (monGop.Any(x => x.SoLuong > 50))
                    return BadRequest(new { thongBao = "Số lượng mỗi món đặt trước tối đa 50 phần!" });

                var monIds = monGop.Select(x => x.MonAnId).ToList();
                var monDict = await _db.MonAns.AsNoTracking()
                    .Where(m => monIds.Contains(m.Id))
                    .ToDictionaryAsync(m => m.Id);

                foreach (var item in monGop)
                {
                    if (!monDict.TryGetValue(item.MonAnId, out var monDb))
                        return BadRequest(new { thongBao = $"Không tìm thấy món ăn #{item.MonAnId} trong thực đơn!" });

                    if (!monDb.ConHang)
                        return BadRequest(new { thongBao = $"Món \"{monDb.TenMon}\" hiện tạm ngừng phục vụ, vui lòng bỏ chọn!" });

                    decimal thanhTien = monDb.Gia * item.SoLuong;
                    tongTienMon += thanhTien;
                    chiTietMon.Add(new {
                        monAnId = monDb.Id,
                        tenMon = monDb.TenMon,
                        soLuong = item.SoLuong,
                        donGia = monDb.Gia,
                        thanhTien
                    });
                }
            }

            return Ok(new {
                banAnId = ban.Id,
                tenBan = ban.TenBan,
                tienCocChuan = ban.TienCoc,
                tienCoc,
                tongTienMon,
                tongDuKien = tongTienMon,
                phuongThucThanhToan = dungQr ? "qr" : "taiquan",
                batBuocCoc,
                lyDoBatBuocCoc,
                cheDoVietQrDemo = taiKhoanVietQr?.CheDoDemo == true,
                soPhutGiuBan = ThoiHanCoc.SoPhutGiuBan,
                chiTietMon
            });
        }

        // POST /api/DonDatBan - Tạo đơn đặt bàn (chống đặt trùng đồng thời bằng Transaction + SQL sp_getapplock)
        [HttpPost]
        public async Task<IActionResult> TaoDon([FromBody] TaoDonDto dto)
        {
            var currentUser = AuthHelper.LayTaiKhoanXacThuc(Request);
            if (currentUser == null)
                return StatusCode(401, new { thongBao = "Phiên đăng nhập không hợp lệ hoặc tài khoản đã bị khóa!" });

            if (dto.KhoaYeuCau == Guid.Empty)
                return BadRequest(new { thongBao = "Khóa yêu cầu đặt bàn không hợp lệ!" });

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (dto.KhoaYeuCau is Guid khoa)
            {
                if (!await _db.KhoaYeuCauDatBanAsync(currentUser.Id, khoa))
                    return XungDotKhoaYeuCau();

                var yeuCau = await _db.YeuCauDatBans.FindAsync(currentUser.Id, khoa);
                if (yeuCau?.DaHuy == true)
                    return YeuCauDaHuy();
                if (yeuCau?.DonDatBanId is int donId)
                    return await KetQuaDonDaLuu(donId);
            }

            int targetUserId = AuthHelper.LaStaff(Request) && dto.TaiKhoanId > 0
                ? dto.TaiKhoanId
                : currentUser.Id;

            if (!AuthHelper.LaStaff(Request) && dto.TaiKhoanId > 0 && dto.TaiKhoanId != currentUser.Id)
                return StatusCode(403, new { thongBao = "Bạn chỉ có thể đặt bàn bằng chính tài khoản đang đăng nhập!" });

            if (dto.BanAnId <= 0)
                return BadRequest(new { thongBao = "Chưa chọn bàn!" });

            if (dto.SoNguoi <= 0 || dto.SoNguoi > 20)
                return BadRequest(new { thongBao = "Số lượng khách phải từ 1 đến 20 người!" });

            var loiGioDat = LichDatBan.KiemTraGioDat(dto.NgayDen, LichDatBan.GioHienTai());
            if (loiGioDat != null)
                return BadRequest(new { thongBao = loiGioDat });

            var khach = await _db.TaiKhoans.FindAsync(targetUserId);
            if (khach == null) return BadRequest(new { thongBao = "Không tìm thấy tài khoản!" });
            if (khach.TrangThai == "BiKhoa")
                return StatusCode(403, new { thongBao = "Tài khoản của bạn đang bị khóa, không thể đặt bàn!" });

            // Validate & chuẩn bị danh sách món đặt trước (giá lấy hoàn toàn từ SQL Server)
            var monDaXacNhan = (dto.DanhSachMon ?? [])
                .Where(x => x.MonAnId > 0 && x.SoLuong > 0)
                .ToList();
            var monGop = monDaXacNhan
                .GroupBy(x => x.MonAnId)
                .Select(g => new { MonAnId = g.Key, SoLuong = g.Sum(x => (long)x.SoLuong) })
                .ToList();

            if (monGop.Any(x => x.SoLuong > 50))
                return BadRequest(new { thongBao = "Số lượng mỗi món đặt trước tối đa 50 phần!" });

            // Transaction + SQL Server Application Lock theo từng BanAnId để chống race condition khi 2 khách đặt cùng lúc
            try
            {
                if (!await _db.KhoaDatBanAsync(dto.BanAnId))
                {
                    await tx.RollbackAsync();
                    return StatusCode(409, new { thongBao = "Bàn đang có người thao tác đặt chỗ cùng lúc. Vui lòng thử lại sau giây lát!" });
                }

                var hienTai = LichDatBan.GioHienTai();
                loiGioDat = LichDatBan.KiemTraGioDat(dto.NgayDen, hienTai);
                if (loiGioDat != null)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { thongBao = loiGioDat });
                }

                var ban = await _db.BanAns.FindAsync(dto.BanAnId);
                if (ban == null)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { thongBao = "Không tìm thấy bàn!" });
                }
                if (ban.TrangThai == "BaoDuong")
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { thongBao = "Bàn này hiện đang bảo trì, vui lòng chọn bàn khác!" });
                }
                if (dto.NgayDen.Date == hienTai.Date && !await LichDatBan.LoaiBanDangPhucVu(_db, _db.BanAns, dto.NgayDen, hienTai)
                    .AnyAsync(b => b.Id == ban.Id))
                {
                    await tx.RollbackAsync();
                    return StatusCode(409, new { thongBao = "Bàn này đang phục vụ khách. Vui lòng chọn bàn khác trong ngày hôm nay!" });
                }
                if (dto.SoNguoi > ban.SucChua)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { thongBao = $"Bàn {ban.TenBan} chỉ phục vụ tối đa {ban.SucChua} khách, vui lòng chọn bàn phù hợp hơn!" });
                }

                // Giá trị client chỉ dùng để xác nhận tạm tính (khi DaXacNhanTamTinh = true). Giá lưu luôn lấy từ bàn và thực đơn.
                string phuongThuc = (dto.PhuongThucThanhToan ?? "").Trim();
                bool laVietQrTrucTiep = string.Equals(phuongThuc, "qr", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(phuongThuc, "vietqr", StringComparison.OrdinalIgnoreCase);
                bool laVnPayTrucTiep = string.Equals(phuongThuc, "vnpay", StringComparison.OrdinalIgnoreCase);
                bool yeuCauCoc = !string.IsNullOrWhiteSpace(phuongThuc)
                    ? (laVietQrTrucTiep || laVnPayTrucTiep)
                    : dto.TienCoc > 0;

                // Quy tắc bắt buộc cọc: phòng VIP, bàn lớn/đoàn từ 6 khách, hoặc đơn có đặt món trước
                var (batBuocCoc, lyDoBatBuocCoc) = KiemTraBatBuocCoc(ban, dto.SoNguoi, monGop.Count > 0);
                if (batBuocCoc && !yeuCauCoc)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { maLoi = "bat-buoc-coc", thongBao = lyDoBatBuocCoc });
                }

                // Chống spam đặt bàn ảo với đơn không cọc: tối đa 2 đơn không cọc đang ChoDuyet cùng lúc mỗi tài khoản khách
                if (!yeuCauCoc && !AuthHelper.LaStaff(Request))
                {
                    const int GioiHanDonKhongCocChoDuyet = 2;
                    int soDonKhongCocChoDuyet = await ThoiHanCoc.LocDonVanHanh(_db.DonDatBans)
                        .CountAsync(d => d.TaiKhoanId == targetUserId
                            && d.TrangThai == "ChoDuyet"
                            && d.TienCoc <= 0
                            && d.NgayDen >= hienTai.Date);
                    if (soDonKhongCocChoDuyet >= GioiHanDonKhongCocChoDuyet)
                    {
                        await tx.RollbackAsync();
                        return Conflict(new {
                            maLoi = "vuot-gioi-han-khong-coc",
                            thongBao = $"Bạn đang có {soDonKhongCocChoDuyet} đơn không cọc chờ duyệt. Vui lòng chờ nhà hàng xác nhận, hủy đơn cũ hoặc chọn đặt cọc VietQR để đặt thêm bàn!"
                        });
                    }
                }

                decimal tienCocThucTe = yeuCauCoc ? ban.TienCoc : 0m;

                // Chỉ ép cấu hình VietQR khi client chọn rõ phương thức VietQR; client cũ bỏ phương thức thanh toán
                // (có thể gọi VNPay sau đó) không bị gắn nhãn VietQR demo nếu hệ thống chưa bật nhận cọc VietQR thật.
                TaiKhoanVietQr? taiKhoanVietQr = null;
                if (tienCocThucTe > 0)
                {
                    if (laVietQrTrucTiep)
                    {
                        taiKhoanVietQr = CauHinhVietQr.LayTaiKhoan(_cfg);
                        var loiVietQr = KiemTraCocVietQr(tienCocThucTe, taiKhoanVietQr);
                        if (loiVietQr != null)
                        {
                            await tx.RollbackAsync();
                            return BadRequest(new { thongBao = loiVietQr });
                        }
                    }
                    else if (!laVnPayTrucTiep)
                    {
                        var tkCauHinh = CauHinhVietQr.LayTaiKhoan(_cfg);
                        if (tkCauHinh != null && !tkCauHinh.CheDoDemo && CauHinhVietQr.SoTienHopLe(tienCocThucTe))
                        {
                            taiKhoanVietQr = tkCauHinh;
                        }
                    }
                }

                // Kiểm tra trùng lịch trong Transaction đã khóa độc quyền theo BanAnId (Khung giờ 2 tiếng)
                bool banBiTrung = await LichDatBan.TimDonTrungLich(_db.DonDatBans, dto.NgayDen, DateTime.Now)
                    .AnyAsync(d => d.BanAnId == dto.BanAnId);

                if (banBiTrung)
                {
                    await tx.RollbackAsync();
                    return StatusCode(409, new { thongBao = "Bàn này vừa có khách khác đặt trong khung giờ này! Vui lòng chọn bàn hoặc khung giờ khác." });
                }

                var monAnIds = monGop.Select(x => x.MonAnId).ToList();
                var monAns = monAnIds.Count == 0 ? new Dictionary<int, MonAn>() : await _db.MonAns.AsNoTracking()
                    .Where(x => monAnIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
                foreach (var item in monGop)
                {
                    if (!monAns.TryGetValue(item.MonAnId, out var monDb) || !monDb.ConHang)
                    {
                        await tx.RollbackAsync();
                        return BadRequest(new { thongBao = $"Món ăn #{item.MonAnId} không còn phục vụ. Vui lòng cập nhật danh sách món!" });
                    }
                }

                decimal tongTienMon = monGop.Sum(m => m.SoLuong * monAns[m.MonAnId].Gia);
                bool cheDoDemo = taiKhoanVietQr?.CheDoDemo == true;
                if (!KhopGiaDaXacNhan(dto, tienCocThucTe, monDaXacNhan, monAns) ||
                    (dto.CheDoVietQrDemoDaXacNhan is bool demoDaXacNhan && demoDaXacNhan != cheDoDemo))
                {
                    await tx.RollbackAsync();
                    return Conflict(new {
                        maLoi = "gia-da-thay-doi",
                        thongBao = "Tạm tính hoặc chế độ VietQR đã thay đổi. Vui lòng kiểm tra và xác nhận lại!",
                        tamTinh = new {
                            tienCoc = tienCocThucTe, tienCocChuan = ban.TienCoc, tongTienMon,
                            cheDoVietQrDemo = cheDoDemo,
                            soPhutGiuBan = ThoiHanCoc.SoPhutGiuBan,
                            chiTietMon = monGop.Select(m => new {
                                m.MonAnId, m.SoLuong, donGia = monAns[m.MonAnId].Gia
                            })
                        }
                    });
                }

                var gioTao = DateTime.Now;
                string maDatBan = "DB" + gioTao.ToString("yyyyMMddHHmmss") + Random.Shared.Next(100, 999);

                var don = new DonDatBan
                {
                    MaDatBan = maDatBan,
                    TaiKhoanId = targetUserId,
                    BanAnId = dto.BanAnId,
                    NgayDat = gioTao,
                    NgayDen = dto.NgayDen,
                    SoNguoi = dto.SoNguoi,
                    GhiChu = (dto.GhiChu ?? "").Trim(),
                    TrangThai = "ChoDuyet",
                    TienCoc = tienCocThucTe,
                    HanCocLuc = tienCocThucTe > 0 ? gioTao.AddMinutes(ThoiHanCoc.SoPhutGiuBan) : null,
                    TrangThaiCoc = tienCocThucTe > 0 ? "ChuaThanhToan" : "KhongCanCoc",
                    VietQrDemo = cheDoDemo,
                    VietQrMaNganHang = taiKhoanVietQr?.MaNganHang,
                    VietQrTenNganHang = taiKhoanVietQr?.TenNganHang,
                    VietQrSoTaiKhoan = taiKhoanVietQr?.SoTaiKhoan,
                    VietQrTenChuTaiKhoan = taiKhoanVietQr?.TenChuTaiKhoan
                };

                if (!cheDoDemo && (ban.TrangThai == "Trong" ||
                    (ban.TrangThai == "DangPhucVu" &&
                     !await LichDatBan.BanDangPhucVuHomNay(_db, hienTai).AnyAsync(b => b.Id == ban.Id))))
                {
                    ban.TrangThai = "DaDat";
                    ban.BatDauPhucVuLuc = null;
                }

                _db.DonDatBans.Add(don);
                await _db.SaveChangesAsync();

                if (monGop.Count > 0)
                {
                    foreach (var m in monGop)
                    {
                        var monDb = monAns[m.MonAnId];
                        _db.ChiTietDatMons.Add(new ChiTietDatMon
                        {
                            DonDatBanId = don.Id,
                            MonAnId = m.MonAnId,
                            SoLuong = (int)m.SoLuong,
                            DonGia = monDb.Gia
                        });
                    }
                }

                if (dto.KhoaYeuCau is Guid khoaDaLuu)
                    _db.YeuCauDatBans.Add(new YeuCauDatBan
                    {
                        NguoiGuiId = currentUser.Id, Khoa = khoaDaLuu, DonDatBanId = don.Id
                    });
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return KetQuaTaoDon(don, tongTienMon, yeuCauCoc);
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        private static (bool BatBuocCoc, string? LyDo) KiemTraBatBuocCoc(BanAn ban, int soNguoi, bool coDatMonTruoc)
        {
            if (ban.TienCoc <= 0m) return (false, null);

            var lyDo = new List<string>();
            if (string.Equals(ban.Loai, "VIP", StringComparison.OrdinalIgnoreCase))
                lyDo.Add("phòng VIP");
            if (soNguoi >= 6 || ban.SucChua >= 6)
                lyDo.Add("bàn lớn / đoàn từ 6 khách");
            if (coDatMonTruoc)
                lyDo.Add("có đặt món trước");

            if (lyDo.Count == 0) return (false, null);
            return (true, $"Đơn này bắt buộc đặt cọc VietQR ({string.Join(", ", lyDo)}) để đảm bảo giữ bàn và chuẩn bị món.");
        }

        private static string? KiemTraCocVietQr(decimal tienCoc, TaiKhoanVietQr? taiKhoan)
        {
            if (tienCoc == 0m) return null;
            if (!CauHinhVietQr.SoTienHopLe(tienCoc)) return CauHinhVietQr.ThongBaoSoTien;
            return taiKhoan == null ? CauHinhVietQr.ThongBaoChuaCauHinh : null;
        }

        private static bool KhopGiaDaXacNhan(TaoDonDto dto, decimal tienCoc, List<MonDatDto> monDaXacNhan, Dictionary<int, MonAn> giaHienTai) =>
            !dto.DaXacNhanTamTinh || (
                dto.TienCoc == tienCoc &&
                monDaXacNhan.All(m => m.DonGia == giaHienTai[m.MonAnId].Gia));

        [HttpGet("yeu-cau/{khoa:guid}")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> LayYeuCau(Guid khoa)
        {
            int userId = AuthHelper.LayUserId(Request);
            if (userId == 0) return Unauthorized();
            var yeuCau = await _db.YeuCauDatBans.FindAsync(userId, khoa);
            if (yeuCau?.DaHuy == true) return YeuCauDaHuy();
            if (yeuCau?.DonDatBanId is int donId) return await KetQuaDonDaLuu(donId);
            return NotFound(new { thongBao = "Chưa tìm thấy đơn cho yêu cầu này." });
        }

        [HttpPost("yeu-cau/{khoa:guid}/huy")]
        public async Task<IActionResult> HuyYeuCau(Guid khoa)
        {
            int userId = AuthHelper.LayUserId(Request);
            if (userId == 0) return Unauthorized();
            if (khoa == Guid.Empty) return BadRequest(new { thongBao = "Khóa yêu cầu đặt bàn không hợp lệ!" });

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _db.KhoaYeuCauDatBanAsync(userId, khoa)) return XungDotKhoaYeuCau();
            var yeuCau = await _db.YeuCauDatBans.FindAsync(userId, khoa);
            if (yeuCau?.DaHuy == true) return Ok(new { thongBao = "Đã hủy yêu cầu đặt bàn." });

            if (yeuCau?.DonDatBanId is int donId)
            {
                var banAnId = await _db.DonDatBans.Where(d => d.Id == donId).Select(d => d.BanAnId).SingleAsync();
                if (!await _db.KhoaDatBanAsync(banAnId)) return XungDotKhoaYeuCau();
                var don = await _db.DonDatBans.FindAsync(donId);
                if (don == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });
                if (don.TrangThai != "DaHuy")
                {
                    var loi = await DoiTrangThaiDaKhoa(don, new DoiTrangThaiDonDto { TrangThai = "DaHuy" }, true);
                    if (loi != null) return loi;
                }
            }

            if (yeuCau == null)
            {
                // Giữ dấu hủy để cả yêu cầu tạo đến trễ cũng không thể lưu đơn.
                yeuCau = new YeuCauDatBan { NguoiGuiId = userId, Khoa = khoa };
                _db.YeuCauDatBans.Add(yeuCau);
            }
            yeuCau.DaHuy = true;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { thongBao = "Đã hủy yêu cầu đặt bàn." });
        }

        private IActionResult YeuCauDaHuy() =>
            Conflict(new { maLoi = "yeu-cau-da-huy", thongBao = "Yêu cầu đặt bàn này đã được hủy." });

        private IActionResult XungDotKhoaYeuCau() =>
            Conflict(new { maLoi = "yeu-cau-dang-xu-ly", thongBao = "Yêu cầu đang được xử lý. Vui lòng thử lại." });

        private async Task<IActionResult> KetQuaDonDaLuu(int donId)
        {
            var don = await _db.DonDatBans.FindAsync(donId);
            if (don == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });
            var tongTienMon = await _db.ChiTietDatMons.Where(m => m.DonDatBanId == donId)
                .SumAsync(m => m.SoLuong * m.DonGia);
            return KetQuaTaoDon(don, tongTienMon, don.TienCoc > 0);
        }

        private IActionResult KetQuaTaoDon(DonDatBan don, decimal tongTienMon, bool yeuCauCoc)
        {
            bool hetHan = ThoiHanCoc.DaHetHan(don, DateTime.Now);
            return Ok(new {
                thongBao = "Đặt bàn thành công!",
                donId = don.Id, don.MaDatBan, don.TienCoc, tongTienMon,
                tongDuKien = tongTienMon,
                phuongThucThanhToan = yeuCauCoc ? "qr" : "taiquan",
                cheDoVietQrDemo = ThoiHanCoc.LaDonDemo(don),
                trangThai = hetHan ? "DaHuy" : don.TrangThai,
                trangThaiCoc = hetHan ? ThoiHanCoc.HetHan : don.TrangThaiCoc
            });
        }

        // PUT /api/DonDatBan/5/trang-thai
        [HttpPut("{id}/trang-thai")]
        public async Task<IActionResult> CapNhatTrangThai(int id, [FromBody] DoiTrangThaiDonDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.TrangThai) || !TrangThaiHopLe.Contains(dto.TrangThai))
                return BadRequest(new { thongBao = "Trạng thái đơn đặt bàn không hợp lệ!" });

            if (!string.IsNullOrWhiteSpace(dto.TrangThaiCoc) && !TrangThaiCocHopLe.Contains(dto.TrangThaiCoc))
                return BadRequest(new { thongBao = "Trạng thái tiền cọc không hợp lệ!" });

            var thongTinDon = await _db.DonDatBans
                .Where(d => d.Id == id)
                .Select(d => new { d.BanAnId, d.TaiKhoanId })
                .FirstOrDefaultAsync();
            if (thongTinDon == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });

            var userId = AuthHelper.LayUserId(Request);
            bool laKhachHang = AuthHelper.LaCustomer(Request);

            if (laKhachHang)
            {
                if (thongTinDon.TaiKhoanId != userId)
                    return StatusCode(403, new { thongBao = "Bạn không có quyền thao tác trên đơn của khách hàng khác!" });
                if (dto.TrangThai != "DaHuy")
                    return StatusCode(403, new { thongBao = "Khách hàng chỉ có quyền hủy đơn đặt bàn!" });
            }
            else if (!AuthHelper.LaStaff(Request))
            {
                return StatusCode(403, new { thongBao = "Bạn không có quyền cập nhật trạng thái đơn đặt bàn!" });
            }

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _db.KhoaDatBanAsync(thongTinDon.BanAnId))
                return StatusCode(409, new { thongBao = "Bàn đang được xử lý bởi thao tác khác. Vui lòng thử lại sau giây lát!" });

            var don = await _db.DonDatBans.FindAsync(id);
            if (don == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });

            var loi = await DoiTrangThaiDaKhoa(don, dto, laKhachHang);
            if (loi != null) return loi;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { thongBao = "Cập nhật thành công!", trangThai = don.TrangThai, trangThaiCoc = don.TrangThaiCoc });
        }

        private async Task<IActionResult?> DoiTrangThaiDaKhoa(DonDatBan don, DoiTrangThaiDonDto dto, bool laKhachHang)
        {
            var thoiDiemKiemTraCoc = DateTime.Now;
            var hienTai = LichDatBan.GioHienTai();
            if (dto.TrangThai != "DaHuy" && ThoiHanCoc.DaHetHan(don, thoiDiemKiemTraCoc))
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoHetHan });

            if (laKhachHang)
            {
                if (don.TrangThai != "ChoDuyet")
                    return BadRequest(new { thongBao = "Đơn đã được xác nhận hoặc đang phục vụ, không thể tự hủy!" });
                if (don.TrangThaiCoc is "DaThanhToan" or ThoiHanCoc.ChoDoiSoat)
                    return BadRequest(new { thongBao = "Đơn đã báo chuyển hoặc đã thanh toán cọc. Vui lòng liên hệ nhà hàng để được hỗ trợ hủy!" });
                if (!ThoiHanCoc.LaDonDemo(don) && !ThoiHanCoc.ConHanTuHuy(don.NgayDen, hienTai))
                    return Conflict(new { maLoi = "qua-han-tu-huy", thongBao = ThoiHanCoc.ThongBaoHanHuy });
            }

            if (ThoiHanCoc.LaDonDemo(don))
            {
                if (dto.TrangThai != "DaHuy" || !string.IsNullOrWhiteSpace(dto.TrangThaiCoc))
                    return Conflict(new { thongBao = "Đơn VietQR demo chỉ có thể hủy." });

                don.TrangThai = "DaHuy";
                return null;
            }

            // Nếu Staff/Admin mở lại đơn đã hủy/hoàn thành sang trạng thái hoạt động, kiểm tra xem bàn có bị trùng lịch không
            bool dangKichHoatLai = (don.TrangThai == "DaHuy" || don.TrangThai == "HoanThanh")
                && (dto.TrangThai == "ChoDuyet" || dto.TrangThai == "DaXacNhan" || dto.TrangThai == "DangAn");
            bool ghiNhanCoc = dto.TrangThaiCoc == "DaThanhToan" && don.TrangThaiCoc != "DaThanhToan";
            if (ghiNhanCoc && ThoiHanCoc.CanPhanLoaiCoc(don))
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoChuaPhanLoai });
            if ((dangKichHoatLai && don.TrangThaiCoc == ThoiHanCoc.HetHan) ||
                (ghiNhanCoc && ThoiHanCoc.CanKiemTraGioChuyen(don, thoiDiemKiemTraCoc)))
                return Conflict(new { thongBao = "Vui lòng dùng chức năng xác nhận cọc để đối chiếu giờ chuyển trước khi giữ lại bàn!" });

            if (dangKichHoatLai)
            {
                string trangThaiCocMoi = string.IsNullOrWhiteSpace(dto.TrangThaiCoc) ? don.TrangThaiCoc : dto.TrangThaiCoc;
                if (ThoiHanCoc.HanCoc(dto.TrangThai, trangThaiCocMoi, don.TienCoc, don.NgayDat, don.HanCocLuc) <= thoiDiemKiemTraCoc)
                    return Conflict(new { thongBao = ThoiHanCoc.ThongBaoHetHan });
            }

            if (dangKichHoatLai || (ghiNhanCoc && dto.TrangThai is "ChoDuyet" or "DaXacNhan" or "DangAn"))
            {
                bool biTrung = await LichDatBan.TimDonTrungLich(_db.DonDatBans, don.NgayDen, thoiDiemKiemTraCoc)
                    .AnyAsync(d => d.Id != don.Id && d.BanAnId == don.BanAnId);

                if (biTrung)
                    return StatusCode(409, new { thongBao = "Bàn đã có lịch đặt khác trong cùng khung giờ!" });
            }

            var ban = await _db.BanAns.FindAsync(don.BanAnId);

            bool dangPhucVuDon = don.TrangThai == "DangAn" && (don.BatDauPhucVuLuc ?? don.NgayDen) >= hienTai.Date;
            bool laDonDangAnCu = don.TrangThai == "DangAn" && !dangPhucVuDon;
            bool batDauPhucVu = dto.TrangThai == "DangAn" && !dangPhucVuDon;
            if (batDauPhucVu)
            {
                if (don.NgayDen.Date != hienTai.Date)
                    return Conflict(new { thongBao = "Chỉ có thể bắt đầu phục vụ vào ngày hẹn theo giờ Việt Nam!" });
                if (ban != null && ban.TrangThai == "BaoDuong")
                    return Conflict(new { thongBao = "Bàn hiện đang bảo trì, không thể bắt đầu phục vụ!" });

                if (await LichDatBan.DonDangPhucVu(_db.DonDatBans, hienTai.Date)
                    .AnyAsync(d => d.Id != don.Id && d.BanAnId == don.BanAnId))
                    return Conflict(new { thongBao = "Bàn đang phục vụ đơn khác. Vui lòng hoàn tất đơn đó trước!" });

                // Chặn xếp đơn đặt trước vào bàn đang có khách vãng lai (DangPhucVu trong ngày hôm nay chưa gắn đơn DangAn)
                if (await LichDatBan.BanDangPhucVuHomNay(_db, hienTai).AnyAsync(b => b.Id == don.BanAnId))
                    return Conflict(new { thongBao = "Bàn hiện đang phục vụ khách khác. Vui lòng hoàn tất lượt phục vụ hiện tại trước khi nhận đơn này!" });
            }

            if (batDauPhucVu) don.BatDauPhucVuLuc = hienTai;
            else if (dto.TrangThai != "DangAn") don.BatDauPhucVuLuc = null;

            don.TrangThai = dto.TrangThai;
            if (!string.IsNullOrWhiteSpace(dto.TrangThaiCoc) && AuthHelper.LaStaff(Request))
            {
                don.TrangThaiCoc = dto.TrangThaiCoc;
                if (dto.TrangThaiCoc == "DaThanhToan" && don.TrangThai == "ChoDuyet")
                {
                    don.TrangThai = "DaXacNhan";
                }
            }

            if (ban != null && ban.TrangThai != "BaoDuong")
            {
                bool donDaKetThuc = don.TrangThai == "DaHuy" || don.TrangThai == "HoanThanh";
                // Nếu bàn đang ở trạng thái DangPhucVu từ ngày trước (hoặc chưa có BatDauPhucVuLuc đi kèm đơn DangAn cũ),
                // khi đóng/chuyển đơn cũ phải giải phóng cờ DangPhucVu cũ thay vì để bàn bị khóa ngược trở lại.
                bool banDangPhucVuCu = ban.TrangThai == "DangPhucVu" &&
                    (ban.BatDauPhucVuLuc < hienTai.Date || (ban.BatDauPhucVuLuc == null && laDonDangAnCu));

                if (don.TrangThai == "DangAn")
                {
                    ban.TrangThai = "DangPhucVu";
                    ban.BatDauPhucVuLuc = don.BatDauPhucVuLuc ?? don.NgayDen;
                }
                else if (dangPhucVuDon || banDangPhucVuCu || (donDaKetThuc && ban.TrangThai != "DangPhucVu"))
                {
                    var donDangAnKhac = await LichDatBan.DonDangPhucVu(_db.DonDatBans, hienTai.Date)
                        .Where(d => d.Id != don.Id && d.BanAnId == ban.Id)
                        .Select(d => new { BatDau = d.BatDauPhucVuLuc ?? d.NgayDen }).FirstOrDefaultAsync();
                    if (donDangAnKhac != null)
                    {
                        ban.TrangThai = "DangPhucVu";
                        ban.BatDauPhucVuLuc = donDangAnKhac.BatDau;
                    }
                    else
                    {
                        bool conDon = !donDaKetThuc || await LichDatBan.DonGiuBanHienTai(_db, hienTai, thoiDiemKiemTraCoc)
                            .AnyAsync(d => d.Id != don.Id && d.BanAnId == ban.Id);
                        ban.TrangThai = conDon ? "DaDat" : "Trong";
                        ban.BatDauPhucVuLuc = null;
                    }
                }
                else if (!donDaKetThuc && ban.TrangThai == "Trong")
                {
                    ban.TrangThai = "DaDat";
                }
            }

            return null;
        }

        [HttpPut("{id}/phan-loai-coc")]
        public async Task<IActionResult> PhanLoaiCoc(int id, [FromBody] PhanLoaiCocDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên được phân loại đơn cọc cũ." });
            if (dto.Demo is not bool demo)
                return BadRequest(new { thongBao = "Vui lòng chọn kết quả đối soát." });

            var banId = await _db.DonDatBans.Where(d => d.Id == id).Select(d => (int?)d.BanAnId).SingleOrDefaultAsync();
            if (banId == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _db.KhoaDatBanAsync(banId.Value))
                return Conflict(new { thongBao = "Bàn đang được xử lý. Vui lòng thử lại." });
            var don = await _db.DonDatBans.FindAsync(id);
            if (don == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });
            if (!ThoiHanCoc.CanPhanLoaiCoc(don))
                return Conflict(new { thongBao = "Đơn này đã được phân loại hoặc không cần đối soát." });
            if (demo && don.TrangThai == "DangAn")
                return Conflict(new { thongBao = "Vui lòng hoàn tất lượt đang phục vụ trước khi phân loại đơn demo." });

            var hienTai = DateTime.Now;
            bool dangGiuBan = demo && await ThoiHanCoc.LocDonDangGiuBan(_db.DonDatBans, hienTai).AnyAsync(d => d.Id == id);
            don.VietQrDemo = demo;
            don.DaPhanLoaiCoc = true;
            await _db.SaveChangesAsync();
            if (dangGiuBan && !await LichDatBan.DonGiuBanHienTai(_db, LichDatBan.GioHienTai(), hienTai).AnyAsync(d => d.BanAnId == banId.Value))
            {
                await _db.BanAns.Where(b => b.Id == banId.Value && b.TrangThai == "DaDat")
                    .ExecuteUpdateAsync(b => b.SetProperty(x => x.TrangThai, "Trong"));
            }
            await tx.CommitAsync();
            return Ok(new { thongBao = "Đã lưu kết quả phân loại cọc." });
        }

        // GET /api/DonDatBan/thong-ke
        [HttpGet("thong-ke")]
        public async Task<IActionResult> ThongKe()
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới được xem thống kê!" });

            var homNay = DateTime.Today;
            var thoiDiemKiemTraCoc = DateTime.Now;
            var donThat = ThoiHanCoc.LocDonVanHanh(_db.DonDatBans);
            var donHetHanIds = ThoiHanCoc.TimDonHetHan(donThat, thoiDiemKiemTraCoc).Select(d => d.Id);
            var hienTai = LichDatBan.GioHienTai();
            var banDangPhucVu = LichDatBan.BanDangPhucVuHomNay(_db, hienTai);
            var donGiuBan = LichDatBan.DonGiuBanHienTai(_db, hienTai, thoiDiemKiemTraCoc);
            return Ok(new {
                tongDatBan = await donThat.CountAsync(),
                datBanHomNay = await donThat.CountAsync(d => d.NgayDen.Date == homNay && d.TrangThai != "DaHuy" && !donHetHanIds.Contains(d.Id)),
                choDuyet = await donThat.CountAsync(d => d.TrangThai == "ChoDuyet" && !donHetHanIds.Contains(d.Id)),
                daXacNhan = await donThat.CountAsync(d => d.TrangThai == "DaXacNhan" && !donHetHanIds.Contains(d.Id)),
                daHuy = await donThat.CountAsync(d => d.TrangThai == "DaHuy" || donHetHanIds.Contains(d.Id)),
                banTrong = await _db.BanAns.CountAsync(b => b.TrangThai == "Trong" ||
                    (b.TrangThai == "DangPhucVu" && !banDangPhucVu.Any(x => x.Id == b.Id) && !donGiuBan.Any(d => d.BanAnId == b.Id))),
                tongCocChoPhanLoai = await donThat.Where(d => d.VietQrDemo != false && d.TrangThaiCoc == "DaThanhToan" && d.TrangThai != "DaHuy")
                    .SumAsync(d => d.TienCoc),
                tongDoanhThuCoc = await ThoiHanCoc.LocCocDaPhanLoaiThat(_db.DonDatBans)
                    .Where(d => d.TrangThaiCoc == "DaThanhToan" && d.TrangThai != "DaHuy")
                    .SumAsync(d => d.TienCoc)
            });
        }

        // GET /api/DonDatBan/doanh-thu-thang
        [HttpGet("doanh-thu-thang")]
        public async Task<IActionResult> DoanhThuThang()
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới được xem doanh thu!" });

            int nam = DateTime.Now.Year;
            var data = await ThoiHanCoc.LocCocDaPhanLoaiThat(_db.DonDatBans)
                .Where(d => d.NgayDat.Year == nam && d.TrangThaiCoc == "DaThanhToan" && d.TrangThai != "DaHuy")
                .GroupBy(d => d.NgayDat.Month)
                .Select(g => new { thangSo = g.Key, doanhThu = g.Sum(x => x.TienCoc) })
                .OrderBy(x => x.thangSo)
                .ToListAsync();

            decimal max = data.Count > 0 ? data.Max(x => x.doanhThu) : 1;
            return Ok(data.Select(x => new {
                nam,
                thangSo = x.thangSo,
                thang = x.thangSo.ToString(),
                doanhThu = x.doanhThu,
                phanTram = Math.Round((x.doanhThu / max) * 100, 0)
            }));
        }
    }

    public class PhanLoaiCocDto
    {
        public bool? Demo { get; set; }
    }

    public class TinhTamTinhDto
    {
        public int BanAnId { get; set; }
        public int SoNguoi { get; set; } = 1;
        public string? PhuongThucThanhToan { get; set; } = "taiquan";
        public List<MonDatDto>? DanhSachMon { get; set; }
    }

    public class TaoDonDto
    {
        public int TaiKhoanId { get; set; }
        public int BanAnId { get; set; }
        public DateTime NgayDen { get; set; }
        public int SoNguoi { get; set; } = 1;
        public string? GhiChu { get; set; }
        public decimal? TienCoc { get; set; }
        public bool DaXacNhanTamTinh { get; set; }
        public bool? CheDoVietQrDemoDaXacNhan { get; set; }
        public Guid? KhoaYeuCau { get; set; }
        public string? PhuongThucThanhToan { get; set; }
        public List<MonDatDto>? DanhSachMon { get; set; }
    }

    public class MonDatDto
    {
        public int MonAnId { get; set; }
        public int SoLuong { get; set; }
        public decimal? DonGia { get; set; }
    }

    public class DoiTrangThaiDonDto
    {
        public string TrangThai { get; set; } = "";
        public string? TrangThaiCoc { get; set; }
    }
}
