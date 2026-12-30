using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class MonAnController : ControllerBase
    {
        private static readonly HashSet<string> DanhMucHopLe = new(StringComparer.Ordinal)
        {
            "KhaiVi", "MonChinh", "HaiSan", "MonChay", "DoUong", "TrangMieng"
        };

        private readonly AppDbContext _db;
        public MonAnController(AppDbContext db) { _db = db; }

        // GET /api/MonAn?danhMuc=KhaiVi&tuKhoa=...&sapXep=tang|giam
        [HttpGet]
        public async Task<IActionResult> LayTatCa(
            [FromQuery] string? danhMuc,
            [FromQuery] string? tuKhoa,
            [FromQuery] string? sapXep)
        {
            var q = _db.MonAns.AsNoTracking().AsQueryable();

            if (danhMuc == "HomNay")
                q = q.Where(m => m.ConHang && m.NgayPhucVu == LichDatBan.GioHienTai().Date);
            else if (!string.IsNullOrEmpty(danhMuc) && danhMuc != "TatCa")
                q = q.Where(m => m.DanhMuc == danhMuc);

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var kw = tuKhoa.Trim().ToLowerInvariant().Replace('đ', 'd');
                q = q.Where(m =>
                    EF.Functions.Collate(m.TenMon.ToLower().Replace("đ", "d"), "Latin1_General_100_CI_AI").Contains(kw) ||
                    (m.MoTa != null && EF.Functions.Collate(m.MoTa.ToLower().Replace("đ", "d"), "Latin1_General_100_CI_AI").Contains(kw)));
            }

            q = sapXep switch
            {
                "tang" => q.OrderBy(m => m.Gia).ThenBy(m => m.TenMon),
                "giam" => q.OrderByDescending(m => m.Gia).ThenBy(m => m.TenMon),
                _ => q.OrderBy(m => m.DanhMuc).ThenBy(m => m.TenMon)
            };

            var ds = await q
                .Select(m => new { m.Id, m.TenMon, m.DanhMuc, m.Gia, m.Hinh, m.MoTa, m.NoiBat, m.ConHang, m.NgayPhucVu })
                .ToListAsync();
            return Ok(ds);
        }

        // GET /api/MonAn/noi-bat
        [HttpGet("noi-bat")]
        public async Task<IActionResult> LayNoiBat()
        {
            var ds = await _db.MonAns.AsNoTracking().Where(m => m.NoiBat && m.ConHang)
                .Select(m => new { m.Id, m.TenMon, m.DanhMuc, m.Gia, m.Hinh, m.MoTa })
                .ToListAsync();
            return Ok(ds);
        }

        // GET /api/MonAn/5
        [HttpGet("{id}")]
        public async Task<IActionResult> LayTheoId(int id)
        {
            var m = await _db.MonAns.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (m == null) return NotFound(new { thongBao = "Không tìm thấy món ăn!" });
            return Ok(m);
        }

        // POST /api/MonAn
        [HttpPost]
        public async Task<IActionResult> ThemMon([FromBody] MonAnDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới có quyền thêm món mới vào thực đơn!" });

            if (string.IsNullOrWhiteSpace(dto.TenMon))
                return BadRequest(new { thongBao = "Tên món ăn không được để trống!" });

            if (dto.Gia <= 0)
                return BadRequest(new { thongBao = "Giá bán phải lớn hơn 0!" });

            if (string.IsNullOrWhiteSpace(dto.DanhMuc) || !DanhMucHopLe.Contains(dto.DanhMuc))
                return BadRequest(new { thongBao = "Danh mục món ăn không hợp lệ!" });

            var mon = new MonAn
            {
                TenMon = dto.TenMon.Trim(),
                DanhMuc = dto.DanhMuc,
                Gia = dto.Gia,
                Hinh = dto.Hinh?.Trim() ?? "",
                MoTa = dto.MoTa?.Trim() ?? "",
                NoiBat = dto.NoiBat,
                NgayPhucVu = dto.NgayPhucVu?.ToDateTime(TimeOnly.MinValue),
                ConHang = dto.ConHang
            };
            _db.MonAns.Add(mon);
            await _db.SaveChangesAsync();
            return Ok(new { thongBao = "Thêm món thành công!", id = mon.Id });
        }

        // PUT /api/MonAn/5
        [HttpPut("{id}")]
        public async Task<IActionResult> SuaMon(int id, [FromBody] MonAnDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới có quyền chỉnh sửa thực đơn!" });

            if (string.IsNullOrWhiteSpace(dto.TenMon))
                return BadRequest(new { thongBao = "Tên món ăn không được để trống!" });

            if (dto.Gia <= 0)
                return BadRequest(new { thongBao = "Giá bán phải lớn hơn 0!" });

            if (string.IsNullOrWhiteSpace(dto.DanhMuc) || !DanhMucHopLe.Contains(dto.DanhMuc))
                return BadRequest(new { thongBao = "Danh mục món ăn không hợp lệ!" });

            var mon = await _db.MonAns.FindAsync(id);
            if (mon == null) return NotFound(new { thongBao = "Không tìm thấy món!" });

            mon.TenMon = dto.TenMon.Trim();
            mon.DanhMuc = dto.DanhMuc;
            mon.Gia = dto.Gia;
            mon.Hinh = dto.Hinh?.Trim() ?? "";
            mon.MoTa = dto.MoTa?.Trim() ?? "";
            mon.NoiBat = dto.NoiBat;
            if (dto.CoNgayPhucVu)
                mon.NgayPhucVu = dto.NgayPhucVu?.ToDateTime(TimeOnly.MinValue);
            mon.ConHang = dto.ConHang;

            await _db.SaveChangesAsync();
            return Ok(new { thongBao = "Cập nhật món thành công!" });
        }

        // DELETE /api/MonAn/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> XoaMon(int id)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới có quyền xóa món khỏi thực đơn!" });

            var mon = await _db.MonAns.FindAsync(id);
            if (mon == null) return NotFound(new { thongBao = "Không tìm thấy món!" });

            bool dangDuocThamChieu = await _db.ChiTietDatMons.AnyAsync(c => c.MonAnId == id);
            if (dangDuocThamChieu)
                return BadRequest(new { thongBao = "Món ăn này đã xuất hiện trong lịch sử đặt bàn nên không thể xóa. Hãy tắt trạng thái 'Đang phục vụ' thay thế!" });

            _db.MonAns.Remove(mon);
            await _db.SaveChangesAsync();
            return Ok(new { thongBao = "Xóa món thành công!" });
        }
    }

    public class MonAnDto
    {
        private DateOnly? _ngayPhucVu;

        public string TenMon { get; set; } = "";
        public string DanhMuc { get; set; } = "MonChinh";
        public decimal Gia { get; set; }
        public string? Hinh { get; set; }
        public string? MoTa { get; set; }
        public bool NoiBat { get; set; }
        public DateOnly? NgayPhucVu
        {
            get => _ngayPhucVu;
            set
            {
                _ngayPhucVu = value;
                CoNgayPhucVu = true;
            }
        }
        internal bool CoNgayPhucVu { get; private set; }
        public bool ConHang { get; set; } = true;
    }
}
