using System.Globalization;
using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Google.Apis.Auth;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class TaiKhoanController : ControllerBase
    {
        private const string MatKhauDanhDauTaiKhoanGoogle = "GOOGLE";
        private static readonly object ThamSoNguoiDung = new();
        private static readonly PasswordHasher<object> BoBamMatKhau = new();
        private readonly IConfiguration _cfg;
        private readonly IOptionsMonitor<BearerTokenOptions> _bearerOptions;
        private string? GoogleClientId
        {
            get
            {
                var c1 = _cfg["Authentication:Google:ClientId"];
                if (!string.IsNullOrWhiteSpace(c1) && !c1.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
                    return c1.Trim();
                var c2 = _cfg["GoogleSettings:ClientId"];
                if (!string.IsNullOrWhiteSpace(c2) && !c2.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
                    return c2.Trim();
                return null;
            }
        }

        private bool ChoPhepGoogle(string? origin) =>
            !string.IsNullOrWhiteSpace(origin) &&
            _cfg.GetSection("Authentication:Google:AllowedOrigins").GetChildren()
                .Any(item => string.Equals(item.Value?.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));

        [HttpGet("google-config")]
        public IActionResult CauHinhDangNhapGoogle([FromQuery] string? origin) =>
            Ok(new { clientId = ChoPhepGoogle(origin) ? GoogleClientId : null });

        public TaiKhoanController(IConfiguration cfg, IOptionsMonitor<BearerTokenOptions> bearerOptions)
        {
            _cfg = cfg;
            _bearerOptions = bearerOptions;
        }

        private IActionResult TraKetQuaDangNhap(int taiKhoanId, object user, string message)
        {
            const string scheme = BearerTokenDefaults.AuthenticationScheme;
            var options = _bearerOptions.Get(scheme);
            var danhTinh = new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, taiKhoanId.ToString(CultureInfo.InvariantCulture)) }, scheme);
            var batDau = DateTimeOffset.UtcNow;
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(danhTinh), new AuthenticationProperties
            {
                IssuedUtc = batDau,
                ExpiresUtc = batDau.Add(options.BearerTokenExpiration)
            }, scheme);

            return Ok(new
            {
                message,
                user,
                accessToken = options.BearerTokenProtector.Protect(ticket),
                expiresIn = (int)options.BearerTokenExpiration.TotalSeconds
            });
        }

        private static bool EmailHopLe(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            try
            {
                var addr = new MailAddress(email.Trim());
                return addr.Address.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        // GET /api/TaiKhoan
        [HttpGet]
        public IActionResult LayTatCa()
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { thongBao = "Chỉ Quản trị viên mới được xem danh sách tài khoản!" });

            var ds = new List<object>();
            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();
            using var cmd = new SqlCommand("SELECT Id,HoTen,Email,SoDienThoai,VaiTro,TrangThai FROM TaiKhoan ORDER BY Id DESC", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                ds.Add(new {
                    id = r["Id"],
                    hoTen = r["HoTen"],
                    email = r["Email"],
                    soDienThoai = r["SoDienThoai"],
                    vaiTro = r["VaiTro"],
                    trangThai = r["TrangThai"] != DBNull.Value ? r["TrangThai"] : "HoatDong"
                });
            return Ok(ds);
        }

        // POST /api/TaiKhoan - Admin tạo tài khoản mới (Staff, Customer, Admin)
        [HttpPost]
        public IActionResult TaoTaiKhoanAdmin([FromBody] TaoTaiKhoanDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { message = "Chỉ Quản trị viên mới được tạo tài khoản nội bộ!" });

            if (string.IsNullOrWhiteSpace(dto.HoTen))
                return BadRequest(new { message = "Họ tên không được để trống!" });

            if (!EmailHopLe(dto.Email))
                return BadRequest(new { message = "Định dạng email không hợp lệ!" });

            string matKhau = string.IsNullOrWhiteSpace(dto.MatKhau) ? "123456" : dto.MatKhau.Trim();
            if (matKhau.Length < 6)
                return BadRequest(new { message = "Mật khẩu phải có ít nhất 6 ký tự!" });
            if (matKhau == MatKhauDanhDauTaiKhoanGoogle)
                return BadRequest(new { message = "Vui lòng chọn mật khẩu khác!" });

            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();
            string email = dto.Email.Trim().ToLower();

            using var check = new SqlCommand("SELECT COUNT(*) FROM TaiKhoan WHERE LOWER(LTRIM(RTRIM(Email)))=@Email", conn);
            check.Parameters.AddWithValue("@Email", email);
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                return BadRequest(new { message = "Email đã tồn tại!" });

            string vaiTro = dto.VaiTro is "Admin" or "Staff" or "Customer" ? dto.VaiTro : "Customer";

            using var cmd = new SqlCommand(@"INSERT INTO TaiKhoan(HoTen,Email,SoDienThoai,MatKhau,MatKhauDaBam,VaiTro,TrangThai)
                OUTPUT INSERTED.Id VALUES(@HoTen,@Email,@SDT,@MK,1,@VaiTro,N'HoatDong')", conn);
            cmd.Parameters.AddWithValue("@HoTen", dto.HoTen.Trim());
            cmd.Parameters.AddWithValue("@Email", email);
            cmd.Parameters.AddWithValue("@SDT", dto.SoDienThoai?.Trim() ?? "");
            cmd.Parameters.AddWithValue("@MK", BoBamMatKhau.HashPassword(ThamSoNguoiDung, matKhau));
            cmd.Parameters.AddWithValue("@VaiTro", vaiTro);
            int id = Convert.ToInt32(cmd.ExecuteScalar());

            return Ok(new { message = "Tạo tài khoản thành công!", id });
        }

        // PUT /api/TaiKhoan/{id} - Admin cập nhật thông tin và phân quyền tài khoản
        [HttpPut("{id}")]
        public IActionResult CapNhatTaiKhoan(int id, [FromBody] CapNhatTaiKhoanDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { message = "Chỉ Quản trị viên mới có quyền cập nhật và phân quyền tài khoản!" });

            if (string.IsNullOrWhiteSpace(dto.HoTen))
                return BadRequest(new { message = "Họ tên không được để trống!" });

            int currentUserId = AuthHelper.LayUserId(Request);
            if (currentUserId == id && dto.VaiTro != "Admin")
                return BadRequest(new { message = "Bạn không thể tự hạ quyền Admin của chính mình!" });

            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();

            string vaiTro = dto.VaiTro is "Admin" or "Staff" or "Customer" ? dto.VaiTro : "Customer";
            string sql = @"UPDATE TaiKhoan 
                           SET HoTen = @HoTen, SoDienThoai = @SDT, VaiTro = @VaiTro 
                           WHERE Id = @Id";

            using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@HoTen", dto.HoTen.Trim());
            cmd.Parameters.AddWithValue("@SDT", dto.SoDienThoai?.Trim() ?? "");
            cmd.Parameters.AddWithValue("@VaiTro", vaiTro);

            int rows = cmd.ExecuteNonQuery();
            if (rows == 0) return NotFound(new { message = "Không tìm thấy tài khoản!" });

            return Ok(new { message = "Cập nhật và phân quyền thành công!" });
        }

        // PATCH /api/TaiKhoan/{id}/trang-thai - Admin Khóa / Mở khóa tài khoản
        [HttpPatch("{id}/trang-thai")]
        public IActionResult DoiTrangThaiKhoa(int id, [FromBody] DoiTrangThaiTkDto dto)
        {
            if (!AuthHelper.LaAdmin(Request))
                return StatusCode(403, new { message = "Chỉ Quản trị viên mới có quyền khóa/mở khóa tài khoản!" });

            int currentUserId = AuthHelper.LayUserId(Request);
            if (currentUserId == id)
                return BadRequest(new { message = "Bạn không thể tự khóa tài khoản của chính mình!" });

            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();

            string tt = dto.TrangThai == "BiKhoa" ? "BiKhoa" : "HoatDong";
            using var cmd = new SqlCommand("UPDATE TaiKhoan SET TrangThai = @TT WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@TT", tt);

            int rows = cmd.ExecuteNonQuery();
            if (rows == 0) return NotFound(new { message = "Không tìm thấy tài khoản!" });

            return Ok(new { message = tt == "BiKhoa" ? "Đã khóa tài khoản thành công!" : "Đã mở khóa tài khoản thành công!", trangThai = tt });
        }

        // PUT /api/TaiKhoan/{id}/thong-tin - Khách hàng cập nhật thông tin cá nhân của mình
        [HttpPut("{id}/thong-tin")]
        public IActionResult CapNhatThongTinCaNhan(int id, [FromBody] ThongTinCaNhanDto dto)
        {
            int currentUserId = AuthHelper.LayUserId(Request);
            if (currentUserId == 0 || (currentUserId != id && !AuthHelper.LaAdmin(Request)))
                return StatusCode(403, new { message = "Bạn chỉ có thể cập nhật thông tin của chính mình!" });

            if (string.IsNullOrWhiteSpace(dto.HoTen))
                return BadRequest(new { message = "Họ tên không được để trống!" });

            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();

            using var cmd = new SqlCommand("UPDATE TaiKhoan SET HoTen = @HoTen, SoDienThoai = @SDT WHERE Id = @Id", conn);
            cmd.Parameters.AddWithValue("@Id", id);
            cmd.Parameters.AddWithValue("@HoTen", dto.HoTen.Trim());
            cmd.Parameters.AddWithValue("@SDT", dto.SoDienThoai?.Trim() ?? "");

            int rows = cmd.ExecuteNonQuery();
            if (rows == 0) return NotFound(new { message = "Không tìm thấy tài khoản!" });

            return Ok(new { message = "Cập nhật thông tin cá nhân thành công!" });
        }

        // POST /api/TaiKhoan/dang-ky
        [HttpPost("dang-ky")]
        public IActionResult DangKy([FromBody] DangKyDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.HoTen) || dto.HoTen.Trim().Length < 2)
                return BadRequest(new { message = "Vui lòng nhập họ tên hợp lệ (tối thiểu 2 ký tự)!" });

            if (!EmailHopLe(dto.Email))
                return BadRequest(new { message = "Định dạng email không hợp lệ!" });

            if (string.IsNullOrWhiteSpace(dto.MatKhau) || dto.MatKhau.Trim().Length < 6)
                return BadRequest(new { message = "Mật khẩu phải có ít nhất 6 ký tự!" });
            if (dto.MatKhau.Trim() == MatKhauDanhDauTaiKhoanGoogle)
                return BadRequest(new { message = "Vui lòng chọn mật khẩu khác!" });

            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();
            string email = dto.Email.Trim().ToLower();

            using var check = new SqlCommand("SELECT COUNT(*) FROM TaiKhoan WHERE LOWER(LTRIM(RTRIM(Email)))=@Email", conn);
            check.Parameters.AddWithValue("@Email", email);
            if (Convert.ToInt32(check.ExecuteScalar()) > 0)
                return BadRequest(new { message = "Email đã tồn tại!" });

            using var cmd = new SqlCommand(@"INSERT INTO TaiKhoan(HoTen,Email,SoDienThoai,MatKhau,MatKhauDaBam,VaiTro,TrangThai)
                OUTPUT INSERTED.Id VALUES(@HoTen,@Email,@SDT,@MK,1,N'Customer',N'HoatDong')", conn);
            cmd.Parameters.AddWithValue("@HoTen", dto.HoTen.Trim());
            cmd.Parameters.AddWithValue("@Email", email);
            cmd.Parameters.AddWithValue("@SDT", dto.SoDienThoai?.Trim() ?? "");
            cmd.Parameters.AddWithValue("@MK", BoBamMatKhau.HashPassword(ThamSoNguoiDung, dto.MatKhau.Trim()));
            int id = Convert.ToInt32(cmd.ExecuteScalar());
            return Ok(new { message = "Đăng ký thành công!", id });
        }

        // POST /api/TaiKhoan/dang-nhap
        [HttpPost("dang-nhap")]
        public IActionResult DangNhap([FromBody] DangNhapDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.MatKhau))
                return BadRequest(new { message = "Vui lòng nhập đầy đủ email và mật khẩu!" });

            using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
            conn.Open();
            using var cmd = new SqlCommand(@"SELECT Id,HoTen,Email,SoDienThoai,VaiTro,TrangThai,MatKhau,MatKhauDaBam
                FROM TaiKhoan WHERE LOWER(LTRIM(RTRIM(Email)))=@Email", conn);
            cmd.Parameters.AddWithValue("@Email", dto.Email.Trim().ToLower());
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                string matKhau = dto.MatKhau.Trim();
                string matKhauDaLuu = (string)r["MatKhau"];
                bool daBam = (bool)r["MatKhauDaBam"];
                var ketQua = KiemTraMatKhau(matKhau, matKhauDaLuu, daBam);
                if (ketQua == PasswordVerificationResult.Failed)
                    return Unauthorized(new { message = "Email hoặc mật khẩu không đúng!" });

                string trangThai = r["TrangThai"] != DBNull.Value ? r["TrangThai"].ToString()! : "HoatDong";
                if (trangThai == "BiKhoa")
                {
                    return Unauthorized(new { message = "Tài khoản của bạn đã bị khóa bởi Quản trị viên! Vui lòng liên hệ nhà hàng để được hỗ trợ." });
                }

                int id = Convert.ToInt32(r["Id"]);
                var user = new {
                    id, hoTen = r["HoTen"], email = r["Email"], soDienThoai = r["SoDienThoai"],
                    vaiTro = r["VaiTro"], trangThai
                };
                r.Close();

                if (ketQua == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    using var update = new SqlCommand(@"UPDATE TaiKhoan SET MatKhau=@Moi, MatKhauDaBam=1
                        WHERE Id=@Id AND MatKhauDaBam=@DaBam AND MatKhau COLLATE Latin1_General_100_BIN2=@Cu", conn);
                    update.Parameters.AddWithValue("@Id", id);
                    update.Parameters.AddWithValue("@DaBam", daBam);
                    update.Parameters.AddWithValue("@Cu", matKhauDaLuu);
                    update.Parameters.AddWithValue("@Moi", BoBamMatKhau.HashPassword(ThamSoNguoiDung, matKhau));
                    update.ExecuteNonQuery();
                }

                return TraKetQuaDangNhap(id, user, "Đăng nhập thành công!");
            }
            return Unauthorized(new { message = "Email hoặc mật khẩu không đúng!" });
        }

        private static PasswordVerificationResult KiemTraMatKhau(string matKhau, string daLuu, bool daBam)
        {
            if (daBam)
            {
                try { return BoBamMatKhau.VerifyHashedPassword(ThamSoNguoiDung, daLuu, matKhau); }
                catch (FormatException) { return PasswordVerificationResult.Failed; }
            }

            string cu = daLuu.Trim(' ');
            return cu != MatKhauDanhDauTaiKhoanGoogle &&
                CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(cu), Encoding.UTF8.GetBytes(matKhau))
                ? PasswordVerificationResult.SuccessRehashNeeded
                : PasswordVerificationResult.Failed;
        }

        // POST /api/TaiKhoan/dang-nhap-google
        [HttpPost("dang-nhap-google")]
        public async Task<IActionResult> DangNhapGoogle([FromBody] GoogleDto dto)
        {
            var origin = Request.Headers.Origin.FirstOrDefault() ?? $"{Request.Scheme}://{Request.Host}";
            var clientId = GoogleClientId;
            if (clientId == null || !ChoPhepGoogle(origin))
                return StatusCode(403, new { message = "Đăng nhập Google chưa được bật cho địa chỉ này." });

            if (string.IsNullOrWhiteSpace(dto.IdToken))
                return BadRequest(new { message = "Thiếu mã xác thực Google!" });

            try
            {
                var payload = await GoogleJsonWebSignature.ValidateAsync(dto.IdToken,
                    new GoogleJsonWebSignature.ValidationSettings { Audience = new[] { clientId } });
                if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
                    return Unauthorized(new { message = "Email Google chưa được xác minh!" });

                string email = payload.Email.Trim().ToLower();
                string hoTen = string.IsNullOrWhiteSpace(payload.Name) ? email : payload.Name;

                using var conn = new SqlConnection(_cfg.GetConnectionString("NhaHangDb"));
                conn.Open();
                using var find = new SqlCommand("SELECT Id,HoTen,Email,SoDienThoai,VaiTro,TrangThai FROM TaiKhoan WHERE LOWER(LTRIM(RTRIM(Email)))=@Email", conn);
                find.Parameters.AddWithValue("@Email", email);
                using var r = find.ExecuteReader();
                if (r.Read())
                {
                    string trangThai = r["TrangThai"] != DBNull.Value ? r["TrangThai"].ToString()! : "HoatDong";
                    if (trangThai == "BiKhoa")
                    {
                        return Unauthorized(new { message = "Tài khoản của bạn đã bị khóa bởi Quản trị viên!" });
                    }
                    int id = Convert.ToInt32(r["Id"]);
                    return TraKetQuaDangNhap(id, new {
                        id, hoTen = r["HoTen"], email = r["Email"], soDienThoai = r["SoDienThoai"],
                        vaiTro = r["VaiTro"], trangThai
                    }, "Đăng nhập Google thành công!");
                }
                r.Close();

                using var ins = new SqlCommand(@"INSERT INTO TaiKhoan(HoTen,Email,SoDienThoai,MatKhau,VaiTro,TrangThai)
                    OUTPUT INSERTED.Id VALUES(@HoTen,@Email,'',@DanhDauGoogle,N'Customer',N'HoatDong')", conn);
                ins.Parameters.AddWithValue("@HoTen", hoTen);
                ins.Parameters.AddWithValue("@Email", email);
                ins.Parameters.AddWithValue("@DanhDauGoogle", MatKhauDanhDauTaiKhoanGoogle);
                int newId = Convert.ToInt32(ins.ExecuteScalar());
                return TraKetQuaDangNhap(newId, new { id = newId, hoTen, email, soDienThoai = "", vaiTro = "Customer", trangThai = "HoatDong" },
                    "Đăng nhập Google thành công!");
            }
            catch (Exception ex) { return Unauthorized(new { message = "Token không hợp lệ!", error = ex.Message }); }
        }
    }

    public class DangKyDto { public string HoTen { get; set; } = ""; public string Email { get; set; } = ""; public string? SoDienThoai { get; set; } public string MatKhau { get; set; } = ""; }
    public class DangNhapDto { public string Email { get; set; } = ""; public string MatKhau { get; set; } = ""; }
    public class GoogleDto { public string IdToken { get; set; } = ""; }
    public class TaoTaiKhoanDto { public string HoTen { get; set; } = ""; public string Email { get; set; } = ""; public string? SoDienThoai { get; set; } public string? MatKhau { get; set; } public string VaiTro { get; set; } = "Customer"; }
    public class CapNhatTaiKhoanDto { public string HoTen { get; set; } = ""; public string? SoDienThoai { get; set; } public string VaiTro { get; set; } = "Customer"; }
    public class DoiTrangThaiTkDto { public string TrangThai { get; set; } = "HoatDong"; }
    public class ThongTinCaNhanDto { public string HoTen { get; set; } = ""; public string? SoDienThoai { get; set; } }
}
