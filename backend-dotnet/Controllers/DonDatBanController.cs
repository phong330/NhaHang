using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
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
        public DonDatBanController(AppDbContext db) { _db = db; }

        // GET /api/DonDatBan - Tất cả đơn (Staff/Admin)
        [HttpGet]
        public async Task<IActionResult> LayTatCa([FromQuery] string? ngay)
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới có quyền xem tất cả đơn đặt bàn!" });

            var q = _db.DonDatBans.AsQueryable();
            if (!string.IsNullOrEmpty(ngay) && DateTime.TryParse(ngay, out var dt))
                q = q.Where(d => d.NgayDen.Date == dt.Date);

            var ds = await q.OrderByDescending(d => d.Id)
                .Join(_db.TaiKhoans, d => d.TaiKhoanId, tk => tk.Id,
                    (d, tk) => new { d, hoTenKhach = tk.HoTen, emailKhach = tk.Email, sdtKhach = tk.SoDienThoai })
                .Join(_db.BanAns, x => x.d.BanAnId, b => b.Id,
                    (x, b) => new {
                        x.d.Id, x.d.MaDatBan, x.hoTenKhach, x.emailKhach, x.sdtKhach,
                        banAnId = x.d.BanAnId,
                        tenBan = b.TenBan, loaiBan = b.Loai,
                        ngayDen = x.d.NgayDen.ToString("dd/MM/yyyy HH:mm"),
                        x.d.SoNguoi, x.d.GhiChu, x.d.TrangThai,
                        x.d.TienCoc, x.d.TrangThaiCoc,
                        ngayDat = x.d.NgayDat.ToString("dd/MM/yyyy HH:mm")
                    })
                .ToListAsync();
            return Ok(ds);
        }

        // GET /api/DonDatBan/tai-khoan/5
        [HttpGet("tai-khoan/{taiKhoanId}")]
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
                        d.SoNguoi, d.GhiChu, d.TrangThai, d.TienCoc, d.TrangThaiCoc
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

            var ds = donRaw.Select(x => new {
                x.Id, x.MaDatBan, x.BanAnId, x.tenBan, x.loaiBan, x.sucChua,
                x.ngayDen, x.SoNguoi, x.GhiChu, x.TrangThai, x.TienCoc, x.TrangThaiCoc,
                soMonDatTruoc = monTheoDon.TryGetValue(x.Id, out var m) ? m.soMon : 0,
                tongTienMon = monTheoDon.TryGetValue(x.Id, out var m2) ? m2.tongTienMon : 0m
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
            return Ok(new {
                don.Id, don.MaDatBan,
                hoTenKhach = khach?.HoTen, emailKhach = khach?.Email, sdtKhach = khach?.SoDienThoai,
                banAnId = don.BanAnId,
                tenBan = ban?.TenBan, loaiBan = ban?.Loai, sucChua = ban?.SucChua,
                ngayDen = don.NgayDen.ToString("dd/MM/yyyy HH:mm"),
                don.SoNguoi, don.GhiChu, don.TrangThai, don.TienCoc, don.TrangThaiCoc,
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

            bool dungQr = string.Equals(dto.PhuongThucThanhToan, "qr", StringComparison.OrdinalIgnoreCase);
            decimal tienCoc = dungQr ? ban.TienCoc : 0m;

            var chiTietMon = new List<object>();
            decimal tongTienMon = 0m;

            if (dto.DanhSachMon != null && dto.DanhSachMon.Count > 0)
            {
                var monGop = dto.DanhSachMon
                    .Where(x => x.MonAnId > 0 && x.SoLuong > 0)
                    .GroupBy(x => x.MonAnId)
                    .Select(g => new { MonAnId = g.Key, SoLuong = g.Sum(x => x.SoLuong) })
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

            int targetUserId = AuthHelper.LaStaff(Request) && dto.TaiKhoanId > 0
                ? dto.TaiKhoanId
                : currentUser.Id;

            if (!AuthHelper.LaStaff(Request) && dto.TaiKhoanId > 0 && dto.TaiKhoanId != currentUser.Id)
                return StatusCode(403, new { thongBao = "Bạn chỉ có thể đặt bàn bằng chính tài khoản đang đăng nhập!" });

            if (dto.BanAnId <= 0)
                return BadRequest(new { thongBao = "Chưa chọn bàn!" });

            if (dto.SoNguoi <= 0 || dto.SoNguoi > 20)
                return BadRequest(new { thongBao = "Số lượng khách phải từ 1 đến 20 người!" });

            if (dto.NgayDen.Date < DateTime.Today)
                return BadRequest(new { thongBao = "Không được đặt bàn vào ngày trong quá khứ! Vui lòng chọn từ hôm nay trở đi." });

            if (dto.NgayDen < DateTime.Now.AddMinutes(-5))
                return BadRequest(new { thongBao = "Thời gian đến đã qua! Vui lòng chọn khung giờ khác từ thời điểm hiện tại trở đi." });

            // Kiểm tra giờ mở cửa nhận bàn (10:00 - 20:30)
            var phutTrongNgay = dto.NgayDen.Hour * 60 + dto.NgayDen.Minute;
            if (phutTrongNgay < 10 * 60 || phutTrongNgay > 20 * 60 + 30)
                return BadRequest(new { thongBao = "Nhà hàng nhận đặt bàn trong khung giờ từ 10:00 đến 20:30!" });

            var khach = await _db.TaiKhoans.FindAsync(targetUserId);
            if (khach == null) return BadRequest(new { thongBao = "Không tìm thấy tài khoản!" });
            if (khach.TrangThai == "BiKhoa")
                return StatusCode(403, new { thongBao = "Tài khoản của bạn đang bị khóa, không thể đặt bàn!" });

            // Validate & chuẩn bị danh sách món đặt trước (giá lấy hoàn toàn từ SQL Server)
            var monGop = (dto.DanhSachMon ?? new List<MonDatDto>())
                .Where(x => x.MonAnId > 0 && x.SoLuong > 0)
                .GroupBy(x => x.MonAnId)
                .Select(g => new { MonAnId = g.Key, SoLuong = g.Sum(x => x.SoLuong) })
                .ToList();

            if (monGop.Any(x => x.SoLuong > 50))
                return BadRequest(new { thongBao = "Số lượng mỗi món đặt trước tối đa 50 phần!" });

            Dictionary<int, MonAn> monAns = new();
            decimal tongTienMon = 0m;
            if (monGop.Count > 0)
            {
                var monAnIds = monGop.Select(x => x.MonAnId).ToList();
                monAns = await _db.MonAns.AsNoTracking()
                    .Where(x => monAnIds.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id);

                foreach (var item in monGop)
                {
                    if (!monAns.TryGetValue(item.MonAnId, out var monDb))
                        return BadRequest(new { thongBao = $"Không tìm thấy món ăn #{item.MonAnId} trong thực đơn!" });
                    if (!monDb.ConHang)
                        return BadRequest(new { thongBao = $"Món \"{monDb.TenMon}\" hiện tạm ngừng phục vụ, vui lòng bỏ chọn!" });
                    tongTienMon += monDb.Gia * item.SoLuong;
                }
            }

            // Transaction + SQL Server Application Lock theo từng BanAnId để chống race condition khi 2 khách đặt cùng lúc
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            try
            {
                var lockResultParam = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
                var lockResourceParam = new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = $"DatBan_Ban_{dto.BanAnId}" };

                await _db.Database.ExecuteSqlRawAsync(
                    "EXEC @Result = sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000",
                    lockResultParam, lockResourceParam);

                int lockCode = lockResultParam.Value != DBNull.Value ? Convert.ToInt32(lockResultParam.Value) : -999;
                if (lockCode < 0)
                {
                    await tx.RollbackAsync();
                    return StatusCode(409, new { thongBao = "Bàn đang có người thao tác đặt chỗ cùng lúc. Vui lòng thử lại sau giây lát!" });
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
                if (dto.SoNguoi > ban.SucChua)
                {
                    await tx.RollbackAsync();
                    return BadRequest(new { thongBao = $"Bàn {ban.TenBan} chỉ phục vụ tối đa {ban.SucChua} khách, vui lòng chọn bàn phù hợp hơn!" });
                }

                // Kiểm tra trùng lịch trong Transaction đã khóa độc quyền theo BanAnId (Khung giờ 2 tiếng)
                var gioKetThuc = dto.NgayDen.AddHours(2);
                bool banBiTrung = await _db.DonDatBans.AnyAsync(d =>
                    d.BanAnId == dto.BanAnId &&
                    d.TrangThai != "DaHuy" &&
                    d.TrangThai != "HoanThanh" &&
                    d.NgayDen < gioKetThuc &&
                    d.NgayDen.AddHours(2) > dto.NgayDen);

                if (banBiTrung)
                {
                    await tx.RollbackAsync();
                    return StatusCode(409, new { thongBao = "Bàn này vừa có khách khác đặt trong khung giờ này! Vui lòng chọn bàn hoặc khung giờ khác." });
                }

                // Tiền cọc hoàn toàn do Backend tính từ BanAn.TienCoc (không tin số tiền client gửi lên)
                bool yeuCauCoc = !string.IsNullOrWhiteSpace(dto.PhuongThucThanhToan)
                    ? string.Equals(dto.PhuongThucThanhToan, "qr", StringComparison.OrdinalIgnoreCase)
                    : dto.TienCoc > 0;

                decimal tienCocThucTe = yeuCauCoc ? ban.TienCoc : 0m;
                string maDatBan = "DB" + DateTime.Now.ToString("yyyyMMddHHmmss") + Random.Shared.Next(100, 999);

                var don = new DonDatBan
                {
                    MaDatBan = maDatBan,
                    TaiKhoanId = targetUserId,
                    BanAnId = dto.BanAnId,
                    NgayDat = DateTime.Now,
                    NgayDen = dto.NgayDen,
                    SoNguoi = dto.SoNguoi,
                    GhiChu = (dto.GhiChu ?? "").Trim(),
                    TrangThai = "ChoDuyet",
                    TienCoc = tienCocThucTe,
                    TrangThaiCoc = tienCocThucTe > 0 ? "ChuaThanhToan" : "KhongCanCoc"
                };

                if (ban.TrangThai == "Trong")
                {
                    ban.TrangThai = "DaDat";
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
                            SoLuong = m.SoLuong,
                            DonGia = monDb.Gia
                        });
                    }
                    await _db.SaveChangesAsync();
                }

                await tx.CommitAsync();

                return Ok(new {
                    thongBao = "Đặt bàn thành công!",
                    donId = don.Id,
                    maDatBan = don.MaDatBan,
                    tienCoc = don.TienCoc,
                    tongTienMon,
                    tongDuKien = tongTienMon,
                    phuongThucThanhToan = yeuCauCoc ? "qr" : "taiquan"
                });
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        // PUT /api/DonDatBan/5/trang-thai
        [HttpPut("{id}/trang-thai")]
        public async Task<IActionResult> CapNhatTrangThai(int id, [FromBody] DoiTrangThaiDonDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.TrangThai) || !TrangThaiHopLe.Contains(dto.TrangThai))
                return BadRequest(new { thongBao = "Trạng thái đơn đặt bàn không hợp lệ!" });

            if (!string.IsNullOrWhiteSpace(dto.TrangThaiCoc) && !TrangThaiCocHopLe.Contains(dto.TrangThaiCoc))
                return BadRequest(new { thongBao = "Trạng thái tiền cọc không hợp lệ!" });

            var don = await _db.DonDatBans.FindAsync(id);
            if (don == null) return NotFound(new { thongBao = "Không tìm thấy đơn!" });

            var userId = AuthHelper.LayUserId(Request);

            if (AuthHelper.LaCustomer(Request))
            {
                if (don.TaiKhoanId != userId)
                    return StatusCode(403, new { thongBao = "Bạn không có quyền thao tác trên đơn của khách hàng khác!" });
                if (dto.TrangThai != "DaHuy")
                    return StatusCode(403, new { thongBao = "Khách hàng chỉ có quyền hủy đơn đặt bàn!" });
                if (don.TrangThai != "ChoDuyet")
                    return BadRequest(new { thongBao = "Đơn đã được xác nhận hoặc đang phục vụ, không thể tự hủy!" });
                if (don.TrangThaiCoc == "DaThanhToan")
                    return BadRequest(new { thongBao = "Đơn đã thanh toán cọc, vui lòng liên hệ hotline nhà hàng để được hỗ trợ hủy!" });
            }
            else if (!AuthHelper.LaStaff(Request))
            {
                return StatusCode(403, new { thongBao = "Bạn không có quyền cập nhật trạng thái đơn đặt bàn!" });
            }

            // Nếu Staff/Admin mở lại đơn đã hủy/hoàn thành sang trạng thái hoạt động, kiểm tra xem bàn có bị trùng lịch không
            bool dangKichHoatLai = (don.TrangThai == "DaHuy" || don.TrangThai == "HoanThanh")
                && (dto.TrangThai == "ChoDuyet" || dto.TrangThai == "DaXacNhan" || dto.TrangThai == "DangAn");

            if (dangKichHoatLai)
            {
                var gioKetThuc = don.NgayDen.AddHours(2);
                bool biTrung = await _db.DonDatBans.AnyAsync(d =>
                    d.Id != don.Id &&
                    d.BanAnId == don.BanAnId &&
                    d.TrangThai != "DaHuy" &&
                    d.TrangThai != "HoanThanh" &&
                    d.NgayDen < gioKetThuc &&
                    d.NgayDen.AddHours(2) > don.NgayDen);

                if (biTrung)
                    return StatusCode(409, new { thongBao = "Không thể mở lại đơn vì bàn đã có lịch đặt khác trong cùng khung giờ!" });
            }

            don.TrangThai = dto.TrangThai;
            if (!string.IsNullOrWhiteSpace(dto.TrangThaiCoc) && AuthHelper.LaStaff(Request))
            {
                don.TrangThaiCoc = dto.TrangThaiCoc;
                if (dto.TrangThaiCoc == "DaThanhToan" && don.TrangThai == "ChoDuyet")
                {
                    don.TrangThai = "DaXacNhan";
                }
            }

            var ban = await _db.BanAns.FindAsync(don.BanAnId);
            if (ban != null && ban.TrangThai != "BaoDuong")
            {
                if (don.TrangThai == "DaHuy" || don.TrangThai == "HoanThanh")
                {
                    bool conDonKhac = await _db.DonDatBans.AnyAsync(d =>
                        d.Id != don.Id &&
                        d.BanAnId == ban.Id &&
                        (d.TrangThai == "ChoDuyet" || d.TrangThai == "DaXacNhan" || d.TrangThai == "DangAn"));

                    if (!conDonKhac)
                    {
                        ban.TrangThai = "Trong";
                    }
                }
                else if (don.TrangThai == "DangAn")
                {
                    ban.TrangThai = "DangPhucVu";
                }
                else if (don.TrangThai == "DaXacNhan" || don.TrangThai == "ChoDuyet")
                {
                    if (ban.TrangThai == "Trong") ban.TrangThai = "DaDat";
                }
            }

            await _db.SaveChangesAsync();
            return Ok(new { thongBao = "Cập nhật thành công!", trangThai = don.TrangThai, trangThaiCoc = don.TrangThaiCoc });
        }

        // GET /api/DonDatBan/thong-ke
        [HttpGet("thong-ke")]
        public async Task<IActionResult> ThongKe()
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới được xem thống kê!" });

            var homNay = DateTime.Today;
            return Ok(new {
                tongDatBan = await _db.DonDatBans.CountAsync(),
                datBanHomNay = await _db.DonDatBans.CountAsync(d => d.NgayDen.Date == homNay && d.TrangThai != "DaHuy"),
                choDuyet = await _db.DonDatBans.CountAsync(d => d.TrangThai == "ChoDuyet"),
                daXacNhan = await _db.DonDatBans.CountAsync(d => d.TrangThai == "DaXacNhan"),
                daHuy = await _db.DonDatBans.CountAsync(d => d.TrangThai == "DaHuy"),
                banTrong = await _db.BanAns.CountAsync(b => b.TrangThai == "Trong"),
                tongDoanhThuCoc = await _db.DonDatBans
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
            var data = await _db.DonDatBans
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

    public class TinhTamTinhDto
    {
        public int BanAnId { get; set; }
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
        public decimal TienCoc { get; set; } = 0;
        public string? PhuongThucThanhToan { get; set; }
        public List<MonDatDto>? DanhSachMon { get; set; }
    }

    public class MonDatDto
    {
        public int MonAnId { get; set; }
        public int SoLuong { get; set; }
        public decimal DonGia { get; set; }
    }

    public class DoiTrangThaiDonDto
    {
        public string TrangThai { get; set; } = "";
        public string? TrangThaiCoc { get; set; }
    }
}
