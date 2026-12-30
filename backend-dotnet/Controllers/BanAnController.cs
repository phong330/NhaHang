using System.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class BanAnController : ControllerBase
    {
        private static readonly HashSet<string> LoaiBanHopLe = new(StringComparer.OrdinalIgnoreCase)
        {
            "KhuA", "KhuB", "VIP", "Thuong", "SanVuon", "NgoaiTroi"
        };

        private static readonly HashSet<string> TrangThaiBanHopLe = new(StringComparer.Ordinal)
        {
            "Trong", "DaDat", "DangPhucVu", "BaoDuong"
        };

        private readonly AppDbContext _context;

        public BanAnController(AppDbContext context)
        {
            _context = context;
        }

        // GET /api/BanAn - Lấy tất cả bàn ăn
        [HttpGet]
        public async Task<IActionResult> LayTatCaBan()
        {
            var hienTai = LichDatBan.GioHienTai();
            var banDangPhucVu = LichDatBan.BanDangPhucVuHomNay(_context, hienTai);
            var donGiuBan = LichDatBan.DonGiuBanHienTai(_context, hienTai, DateTime.Now);
            var danhSach = await _context.BanAns
                .AsNoTracking()
                .OrderBy(b => b.Id)
                .Select(b => new
                {
                    id = b.Id,
                    tenBan = b.TenBan,
                    loai = b.Loai,
                    sucChua = b.SucChua,
                    trangThai = b.TrangThai == "DangPhucVu" && !banDangPhucVu.Any(x => x.Id == b.Id)
                        ? donGiuBan.Any(d => d.BanAnId == b.Id) ? "DaDat" : "Trong"
                        : b.TrangThai,
                    moTa = b.MoTa,
                    hinh = b.Hinh,
                    tienCoc = b.TienCoc
                })
                .ToListAsync();

            return Ok(danhSach);
        }

        // GET /api/BanAn/trong?ngayDen=2026-12-25T19:00&soNguoi=4
        [HttpGet("trong")]
        public async Task<IActionResult> LayBanConTrong(
            [FromQuery] DateTime ngayDen,
            [FromQuery] int soNguoi = 1)
        {
            if (soNguoi < 1 || soNguoi > 20)
                return BadRequest(new { thongBao = "Số lượng khách phải từ 1 đến 20 người!" });

            var hienTai = LichDatBan.GioHienTai();
            var loiGioDat = LichDatBan.KiemTraGioDat(ngayDen, hienTai);
            if (loiGioDat != null)
                return BadRequest(new { thongBao = loiGioDat });

            var banTrong = await LichDatBan.TimBanTrong(_context, ngayDen, hienTai, soNguoi)
                .OrderBy(b => b.SucChua)
                .ThenBy(b => b.Id)
                .Select(b => new
                {
                    id = b.Id,
                    tenBan = b.TenBan,
                    loai = b.Loai,
                    sucChua = b.SucChua,
                    moTa = b.MoTa,
                    hinh = b.Hinh,
                    tienCoc = b.TienCoc
                })
                .ToListAsync();

            return Ok(banTrong);
        }

        // GET /api/BanAn/5 - Chi tiết bàn
        [HttpGet("{id}")]
        public async Task<IActionResult> LayBanTheoId(int id)
        {
            var ban = await _context.BanAns.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
            if (ban == null)
                return NotFound(new { thongBao = "Không tìm thấy bàn!" });

            var hienTai = LichDatBan.GioHienTai();
            if (ban.TrangThai == "DangPhucVu" &&
                !await LichDatBan.BanDangPhucVuHomNay(_context, hienTai).AnyAsync(b => b.Id == id))
            {
                bool conDon = await LichDatBan.DonGiuBanHienTai(_context, hienTai, DateTime.Now).AnyAsync(d => d.BanAnId == id);
                ban.TrangThai = conDon ? "DaDat" : "Trong";
                ban.BatDauPhucVuLuc = null;
            }

            return Ok(ban);
        }

        // POST /api/BanAn - Thêm bàn mới (Admin)
        [HttpPost]
        public async Task<IActionResult> ThemBan([FromBody] BanAnDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới có quyền thêm bàn mới!" });

            if (string.IsNullOrWhiteSpace(dto.TenBan))
                return BadRequest(new { thongBao = "Tên bàn không được để trống!" });

            if (dto.SucChua < 1 || dto.SucChua > 50)
                return BadRequest(new { thongBao = "Sức chứa phải từ 1 đến 50 khách!" });

            if (dto.TienCoc < 0)
                return BadRequest(new { thongBao = "Tiền cọc không được âm!" });
            if (!decimal.IsInteger(dto.TienCoc))
                return BadRequest(new { thongBao = "Tiền cọc phải là số nguyên theo đơn vị đồng!" });

            string loai = !string.IsNullOrWhiteSpace(dto.Loai) && LoaiBanHopLe.Contains(dto.Loai.Trim())
                ? dto.Loai.Trim()
                : "KhuA";

            var ban = new BanAn
            {
                TenBan = dto.TenBan.Trim(),
                Loai = loai,
                SucChua = dto.SucChua,
                TrangThai = "Trong",
                MoTa = dto.MoTa?.Trim() ?? "",
                Hinh = dto.Hinh?.Trim() ?? "",
                TienCoc = dto.TienCoc
            };

            _context.BanAns.Add(ban);
            await _context.SaveChangesAsync();

            return Ok(new { thongBao = "Thêm bàn thành công!", id = ban.Id });
        }

        // PUT /api/BanAn/5 - Sửa thông tin bàn (Admin)
        [HttpPut("{id}")]
        public async Task<IActionResult> SuaBan(int id, [FromBody] BanAnDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới có quyền sửa thông tin bàn!" });

            if (string.IsNullOrWhiteSpace(dto.TenBan))
                return BadRequest(new { thongBao = "Tên bàn không được để trống!" });

            if (dto.SucChua < 1 || dto.SucChua > 50)
                return BadRequest(new { thongBao = "Sức chứa phải từ 1 đến 50 khách!" });

            if (dto.TienCoc < 0)
                return BadRequest(new { thongBao = "Tiền cọc không được âm!" });

            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _context.KhoaDatBanAsync(id))
                return Conflict(new { thongBao = "Bàn đang được xử lý. Vui lòng thử lại sau giây lát!" });

            var ban = await _context.BanAns.FindAsync(id);
            if (ban == null)
                return NotFound(new { thongBao = "Không tìm thấy bàn!" });

            if (dto.TienCoc != ban.TienCoc && !decimal.IsInteger(dto.TienCoc))
                return BadRequest(new { thongBao = "Tiền cọc phải là số nguyên theo đơn vị đồng!" });

            if (dto.SucChua < ban.SucChua)
            {
                var hienTai = LichDatBan.GioHienTai();
                var donGiuBan = LichDatBan.DonGiuBanHienTai(_context, hienTai, DateTime.Now);
                if (await donGiuBan.AnyAsync(d => d.BanAnId == id && d.SoNguoi > dto.SucChua &&
                    (d.TrangThai == "DangAn" || d.NgayDen.AddHours(2) > hienTai)))
                    return Conflict(new { thongBao = "Bàn có đơn còn hiệu lực vượt sức chứa mới. Vui lòng xử lý đơn trước khi giảm số ghế!" });
            }

            string loai = !string.IsNullOrWhiteSpace(dto.Loai) && LoaiBanHopLe.Contains(dto.Loai.Trim())
                ? dto.Loai.Trim()
                : ban.Loai;

            ban.TenBan = dto.TenBan.Trim();
            ban.Loai = loai;
            ban.SucChua = dto.SucChua;
            ban.MoTa = dto.MoTa?.Trim() ?? "";
            ban.Hinh = dto.Hinh?.Trim() ?? "";
            ban.TienCoc = dto.TienCoc;

            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { thongBao = "Cập nhật bàn thành công!" });
        }

        // PATCH /api/BanAn/5/trang-thai - Đổi trạng thái bàn (Staff/Admin)
        [HttpPatch("{id}/trang-thai")]
        public async Task<IActionResult> DoiTrangThai(int id, [FromBody] DoiTrangThaiDto dto)
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Không có quyền đổi trạng thái bàn!" });

            if (string.IsNullOrWhiteSpace(dto.TrangThai) || !TrangThaiBanHopLe.Contains(dto.TrangThai))
                return BadRequest(new { thongBao = "Trạng thái bàn không hợp lệ!" });

            await using var tx = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _context.KhoaDatBanAsync(id))
                return StatusCode(409, new { thongBao = "Bàn đang được xử lý bởi thao tác khác. Vui lòng thử lại sau giây lát!" });

            var ban = await _context.BanAns.FindAsync(id);
            if (ban == null)
                return NotFound(new { thongBao = "Không tìm thấy bàn!" });

            var hienTai = LichDatBan.GioHienTai();
            if (dto.TrangThai != "DangPhucVu" &&
                await LichDatBan.DonDangPhucVu(_context.DonDatBans, hienTai.Date).AnyAsync(d => d.BanAnId == id))
                return Conflict(new { thongBao = "Bàn vẫn có đơn đang phục vụ. Vui lòng hoàn tất đơn trước khi đổi trạng thái bàn!" });

            ban.TrangThai = dto.TrangThai;
            ban.BatDauPhucVuLuc = dto.TrangThai == "DangPhucVu" ? hienTai : null;
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return Ok(new { thongBao = "Cập nhật trạng thái thành công!", trangThai = ban.TrangThai });
        }

        // DELETE /api/BanAn/5 - Xoá bàn (Admin, chặn xóa nếu đã có lịch sử đặt bàn)
        [HttpDelete("{id}")]
        public async Task<IActionResult> XoaBan(int id)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới có quyền xóa bàn!" });

            var ban = await _context.BanAns.FindAsync(id);
            if (ban == null)
                return NotFound(new { thongBao = "Không tìm thấy bàn!" });

            bool coDonLienQuan = await _context.DonDatBans.AnyAsync(d => d.BanAnId == id);
            if (coDonLienQuan)
                return BadRequest(new { thongBao = "Bàn này đã có lịch sử đặt bàn nên không thể xóa. Hãy chuyển trạng thái sang 'Bảo trì' thay thế!" });

            _context.BanAns.Remove(ban);
            await _context.SaveChangesAsync();

            return Ok(new { thongBao = "Xoá bàn thành công!" });
        }
    }

    public class BanAnDto
    {
        public string TenBan { get; set; } = "";
        public string Loai { get; set; } = "KhuA";
        public int SucChua { get; set; } = 4;
        public string? MoTa { get; set; }
        public string? Hinh { get; set; }
        public decimal TienCoc { get; set; } = 100000;
    }

    public class DoiTrangThaiDto
    {
        public string TrangThai { get; set; } = "";
    }
}
