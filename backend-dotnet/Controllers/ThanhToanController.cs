using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using RestaurantApi.Data;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ThanhToanController : ControllerBase
    {
        private readonly IConfiguration _cfg;
        private readonly AppDbContext _db;
        public ThanhToanController(IConfiguration cfg, AppDbContext db) { _cfg = cfg; _db = db; }

        // POST /api/ThanhToan/tao-thanh-toan-vnpay
        // Luôn lấy tiền cọc từ DB, không tin số tiền client gửi. Nếu thiếu cấu hình VNPay Sandbox thì trả về giả lập chế độ test.
        [HttpPost("tao-thanh-toan-vnpay")]
        public async Task<IActionResult> TaoVnPay([FromBody] VnPayDto dto)
        {
            if (!AuthHelper.DaDangNhap(Request))
                return StatusCode(401, new { thongBao = "Vui lòng đăng nhập để tạo giao dịch thanh toán!" });

            if (string.IsNullOrWhiteSpace(dto.MaDatBan))
                return BadRequest(new { thongBao = "Mã đặt bàn không được để trống!" });

            var don = await _db.DonDatBans.FirstOrDefaultAsync(d => d.MaDatBan == dto.MaDatBan.Trim());
            if (don == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn!" });

            if (!AuthHelper.LaStaff(Request) && don.TaiKhoanId != AuthHelper.LayUserId(Request))
                return StatusCode(403, new { thongBao = "Bạn không có quyền thanh toán cho đơn đặt bàn của người khác!" });

            if (don.TrangThai == "DaHuy")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã bị hủy!" });

            if (don.TrangThaiCoc == "DaThanhToan")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã thanh toán cọc!" });

            long soTien = (long)don.TienCoc;
            if (soTien <= 0)
                return BadRequest(new { thongBao = "Đơn đặt bàn này không yêu cầu đặt cọc!" });

            string vnpUrl = _cfg["VnPay:BaseUrl"] ?? "";
            string tmnCode = _cfg["VnPay:TmnCode"] ?? "";
            string hashSecret = _cfg["VnPay:HashSecret"] ?? "";
            string returnUrl = _cfg["VnPay:ReturnUrl"] ?? "";

            // Thiếu khóa VNPay Sandbox -> Giả lập chế độ test rõ ràng (không tự ý xác nhận cọc trên DB nếu chưa có chữ ký thật)
            if (string.IsNullOrWhiteSpace(vnpUrl) || string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(hashSecret))
            {
                return Ok(new
                {
                    cheDoTest = true,
                    giaLap = true,
                    thongBao = "Chưa cấu hình khóa VNPay Sandbox trong appsettings — đang chạy ở chế độ giả lập test.",
                    soTien,
                    paymentUrl = $"http://localhost:4200/thanh-toan-ket-qua?maDatBan={Uri.EscapeDataString(don.MaDatBan)}&trangThai=success&cheDo=test"
                });
            }

            string createDate = DateTime.Now.ToString("yyyyMMddHHmmss");
            long amount = soTien * 100;

            var p = new SortedList<string, string>
            {
                {"vnp_Version","2.1.0"}, {"vnp_Command","pay"}, {"vnp_TmnCode",tmnCode},
                {"vnp_Amount",amount.ToString()}, {"vnp_CreateDate",createDate},
                {"vnp_CurrCode","VND"}, {"vnp_IpAddr",LayIp()}, {"vnp_Locale","vn"},
                {"vnp_OrderInfo",$"Dat coc dat ban {don.MaDatBan}"},
                {"vnp_OrderType","other"}, {"vnp_ReturnUrl",returnUrl}, {"vnp_TxnRef",don.MaDatBan}
            };

            string qs = XayQueryString(p);
            string hash = HmacSha512(hashSecret, qs);
            return Ok(new { cheDoTest = true, giaLap = false, soTien, paymentUrl = vnpUrl + "?" + qs + "&vnp_SecureHash=" + hash });
        }

        // GET /api/ThanhToan/vnpay-return
        [HttpGet("vnpay-return")]
        public async Task<IActionResult> VnPayReturn()
        {
            var q = Request.Query;
            string hashSecret = _cfg["VnPay:HashSecret"] ?? "";
            string vnpHash = q["vnp_SecureHash"].ToString();
            string maDatBan = q["vnp_TxnRef"].ToString();
            string responseCode = q["vnp_ResponseCode"].ToString();

            if (string.IsNullOrWhiteSpace(hashSecret))
                return Redirect($"http://localhost:4200/thanh-toan-ket-qua?maDatBan={Uri.EscapeDataString(maDatBan)}&trangThai=fail&maLoi=chua-cau-hinh-vnpay");

            var p = new SortedList<string, string>();
            foreach (var item in q)
                if (!string.IsNullOrEmpty(item.Value) && item.Key.StartsWith("vnp_") && item.Key != "vnp_SecureHash" && item.Key != "vnp_SecureHashType")
                    p.Add(item.Key, item.Value.ToString());

            if (!HmacSha512(hashSecret, XayQueryString(p)).Equals(vnpHash, StringComparison.OrdinalIgnoreCase))
                return Redirect($"http://localhost:4200/thanh-toan-ket-qua?maDatBan={Uri.EscapeDataString(maDatBan)}&trangThai=fail&maLoi=sai-chu-ky");

            if (responseCode == "00")
            {
                var don = await _db.DonDatBans.FirstOrDefaultAsync(d => d.MaDatBan == maDatBan);
                if (don != null && don.TrangThai != "DaHuy")
                {
                    don.TrangThaiCoc = "DaThanhToan";
                    if (don.TrangThai == "ChoDuyet") don.TrangThai = "DaXacNhan";
                    await _db.SaveChangesAsync();
                }
                return Redirect($"http://localhost:4200/thanh-toan-ket-qua?maDatBan={Uri.EscapeDataString(maDatBan)}&trangThai=success");
            }

            return Redirect($"http://localhost:4200/thanh-toan-ket-qua?maDatBan={Uri.EscapeDataString(maDatBan)}&trangThai=fail&maLoi={Uri.EscapeDataString(responseCode)}");
        }

        // POST /api/ThanhToan/tao-ma-qr (Chế độ test VietQR — chỉ chủ đơn hoặc Staff/Admin được gọi, lấy số tiền cọc từ DB)
        [HttpPost("tao-ma-qr")]
        public async Task<IActionResult> TaoMaQR([FromBody] QRDto dto)
        {
            if (!AuthHelper.DaDangNhap(Request))
                return StatusCode(401, new { thongBao = "Vui lòng đăng nhập để lấy mã VietQR!" });

            if (string.IsNullOrWhiteSpace(dto.MaDatBan))
                return BadRequest(new { thongBao = "Mã đặt bàn không được để trống!" });

            var don = await _db.DonDatBans.FirstOrDefaultAsync(d => d.MaDatBan == dto.MaDatBan.Trim());
            if (don == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn!" });

            if (!AuthHelper.LaStaff(Request) && don.TaiKhoanId != AuthHelper.LayUserId(Request))
                return StatusCode(403, new { thongBao = "Bạn không có quyền lấy mã QR của đơn đặt bàn người khác!" });

            if (don.TrangThai == "DaHuy")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã bị hủy, không thể thanh toán!" });

            if (don.TrangThaiCoc == "DaThanhToan")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã được xác nhận thanh toán cọc trước đó!" });

            long soTien = (long)don.TienCoc;
            if (soTien <= 0)
                return BadRequest(new { thongBao = "Đơn đặt bàn này không yêu cầu thanh toán tiền cọc!" });

            string soTK = "0123456789";
            string nganHang = "MB";
            string chuTK = "NHA HANG PHUONG NAM";
            string noiDung = $"Dat coc {don.MaDatBan}";
            string qrUrl = $"https://img.vietqr.io/image/{nganHang}-{soTK}-compact2.png?amount={soTien}&addInfo={Uri.EscapeDataString(noiDung)}&accountName={Uri.EscapeDataString(chuTK)}";

            return Ok(new
            {
                cheDoTest = true,
                maDatBan = don.MaDatBan,
                soTaiKhoan = soTK,
                nganHang = "MB Bank",
                chuTaiKhoan = chuTK,
                soTien,
                noiDung,
                qrUrl
            });
        }

        // POST /api/ThanhToan/xac-nhan-coc/{id}
        [HttpPost("xac-nhan-coc/{id}")]
        public async Task<IActionResult> XacNhanCoc(int id)
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới có quyền xác nhận cọc!" });

            var don = await _db.DonDatBans.FindAsync(id);
            if (don == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn!" });

            if (don.TrangThai == "DaHuy")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã bị hủy, không thể xác nhận cọc!" });

            if (don.TienCoc <= 0)
                return BadRequest(new { thongBao = "Đơn đặt bàn này không có tiền cọc để xác nhận!" });

            if (don.TrangThaiCoc == "DaThanhToan")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã được xác nhận thanh toán cọc trước đó!" });

            don.TrangThaiCoc = "DaThanhToan";

            if (don.TrangThai == "ChoDuyet")
            {
                don.TrangThai = "DaXacNhan";
            }

            var ban = await _db.BanAns.FindAsync(don.BanAnId);
            if (ban != null && ban.TrangThai == "Trong")
            {
                ban.TrangThai = "DaDat";
            }

            await _db.SaveChangesAsync();
            return Ok(new
            {
                thongBao = "Xác nhận tiền cọc thành công!",
                id = don.Id,
                maDatBan = don.MaDatBan,
                trangThaiCoc = don.TrangThaiCoc,
                trangThai = don.TrangThai
            });
        }

        private string XayQueryString(SortedList<string, string> data)
        {
            var sb = new StringBuilder();
            foreach (var item in data)
            {
                if (sb.Length > 0) sb.Append("&");
                sb.Append(WebUtility.UrlEncode(item.Key)).Append("=").Append(WebUtility.UrlEncode(item.Value));
            }
            return sb.ToString();
        }

        private string HmacSha512(string key, string data)
        {
            using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(key));
            return BitConverter.ToString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).Replace("-", "").ToLower();
        }

        private string LayIp()
        {
            string ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "127.0.0.1";
            return ip == "::1" ? "127.0.0.1" : ip;
        }
    }

    public class VnPayDto { public string MaDatBan { get; set; } = ""; public long SoTien { get; set; } }
    public class QRDto { public string MaDatBan { get; set; } = ""; public long SoTien { get; set; } }
}
