using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using RestaurantApi.Data;
using RestaurantApi.Models;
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
        [Authorize]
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

            if (ThoiHanCoc.LaDonDemo(don))
                return Conflict(new { thongBao = "Đơn VietQR demo không nhận thanh toán." });
            if (ThoiHanCoc.CanPhanLoaiCoc(don))
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoChuaPhanLoai });

            if (don.TrangThai == "DaHuy")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã bị hủy!" });

            if (ThoiHanCoc.DaHetHan(don, DateTime.Now))
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoHetHan });

            if (don.TrangThaiCoc == ThoiHanCoc.ChoDoiSoat)
                return Conflict(new { thongBao = "Nhà hàng đang đối soát khoản cọc của đơn này!" });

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
            if (string.IsNullOrWhiteSpace(vnpUrl) || string.IsNullOrWhiteSpace(tmnCode) ||
                string.IsNullOrWhiteSpace(hashSecret) || string.IsNullOrWhiteSpace(returnUrl))
            {
                return Ok(new
                {
                    cheDoTest = true,
                    giaLap = true,
                    thongBao = "Chưa cấu hình khóa VNPay Sandbox trong appsettings — đang chạy ở chế độ giả lập test.",
                    soTien,
                    paymentUrl = TaoUrlKetQuaVnPay(don.MaDatBan, "demo")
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
                return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "chua-cau-hinh-vnpay"));

            var p = new SortedList<string, string>();
            foreach (var item in q)
                if (!string.IsNullOrEmpty(item.Value) && item.Key.StartsWith("vnp_") && item.Key != "vnp_SecureHash" && item.Key != "vnp_SecureHashType")
                    p.Add(item.Key, item.Value.ToString());

            if (!HmacSha512(hashSecret, XayQueryString(p)).Equals(vnpHash, StringComparison.OrdinalIgnoreCase))
                return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "sai-chu-ky"));

            if (responseCode == "00")
            {
                var thongTinDon = await _db.DonDatBans
                    .Where(d => d.MaDatBan == maDatBan)
                    .Select(d => new { d.Id, d.BanAnId })
                    .FirstOrDefaultAsync();
                if (thongTinDon == null)
                    return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "don-khong-con-hieu-luc"));

                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
                if (!await _db.KhoaDatBanAsync(thongTinDon.BanAnId))
                    return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "cho-doi-soat"));

                var don = await _db.DonDatBans.FindAsync(thongTinDon.Id);
                if (don == null)
                    return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "don-khong-con-hieu-luc"));

                if (q["vnp_TransactionStatus"] != "00" ||
                    !long.TryParse(q["vnp_Amount"], NumberStyles.None, CultureInfo.InvariantCulture, out long soTien) ||
                    soTien != don.TienCoc * 100m)
                    return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "cho-doi-soat"));

                if (don.TrangThaiCoc == "DaThanhToan" && don.TrangThai != "DaHuy")
                    return Redirect(TaoUrlKetQuaVnPay(maDatBan, "success"));

                DateTime? gioChuyen = null;
                if (DateTime.TryParseExact(q["vnp_PayDate"], "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime gioVietNam))
                {
                    gioChuyen = new DateTimeOffset(gioVietNam, TimeSpan.FromHours(7)).LocalDateTime;
                }

                if (await ApDungXacNhanCocAsync(don, gioChuyen) != null)
                    return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", "cho-doi-soat"));

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return Redirect(TaoUrlKetQuaVnPay(maDatBan, "success"));
            }

            return Redirect(TaoUrlKetQuaVnPay(maDatBan, "fail", responseCode));
        }

        [HttpGet("vnpay-ket-qua")]
        [Authorize]
        public async Task<IActionResult> LayKetQuaVnPay([FromQuery] string? maDatBan)
        {
            int userId = AuthHelper.LayUserId(Request);
            if (userId <= 0) return Unauthorized();
            if (string.IsNullOrWhiteSpace(maDatBan)) return BadRequest();

            var donCuaNguoiDung = _db.DonDatBans.AsNoTracking().Where(d => d.MaDatBan == maDatBan.Trim());
            if (!AuthHelper.LaStaff(Request)) donCuaNguoiDung = donCuaNguoiDung.Where(d => d.TaiKhoanId == userId);
            var don = await donCuaNguoiDung.SingleOrDefaultAsync();
            if (don == null) return NotFound();

            return Ok(new { daXacNhanCoc = don.TienCoc > 0 && don.TrangThai != "DaHuy" &&
                don.TrangThaiCoc == "DaThanhToan" && !ThoiHanCoc.LaDonDemo(don) });
        }

        private string TaoUrlKetQuaVnPay(string maDatBan, string trangThai, string? maLoi = null)
        {
            const string trangKetQua = "/thanh-toan-ket-qua";
            var duongDan = Request.PathBase.Add(trangKetQua).Value!;
            if (Uri.TryCreate(_cfg["VnPay:FrontendBaseUrl"], UriKind.Absolute, out var frontend) &&
                frontend.Scheme is ("http" or "https") && string.IsNullOrEmpty(frontend.UserInfo))
                duongDan = frontend.GetLeftPart(UriPartial.Path).TrimEnd('/') + trangKetQua;

            return QueryHelpers.AddQueryString(duongDan, new Dictionary<string, string?>
            {
                ["maDatBan"] = maDatBan,
                ["trangThai"] = trangThai,
                ["maLoi"] = maLoi,
                ["cheDo"] = trangThai == "demo" ? "test" : null
            });
        }

        // POST /api/ThanhToan/tao-ma-qr — chủ đơn hoặc Staff/Admin, lấy số tiền cọc từ DB.
        [HttpPost("tao-ma-qr")]
        [Authorize]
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

            var hanCoc = ThoiHanCoc.HanCoc(don);
            if (hanCoc <= DateTime.Now)
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoHetHan });

            if (don.TrangThaiCoc == ThoiHanCoc.ChoDoiSoat)
                return Conflict(new { thongBao = "Nhà hàng đang đối soát khoản cọc của đơn này!" });

            if (don.TrangThaiCoc == "DaThanhToan")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã được xác nhận thanh toán cọc trước đó!" });

            if (don.TienCoc <= 0)
                return BadRequest(new { thongBao = "Đơn đặt bàn này không yêu cầu thanh toán tiền cọc!" });
            if (!CauHinhVietQr.SoTienHopLe(don.TienCoc))
                return BadRequest(new { thongBao = CauHinhVietQr.ThongBaoSoTien });

            var taiKhoan = CauHinhVietQr.LayTaiKhoanDaLuu(don);
            if (taiKhoan == null)
                return Conflict(new { thongBao = CauHinhVietQr.ThongBaoThieuThongTinDon });

            string noiDung = taiKhoan.CheDoDemo ? $"Demo {don.MaDatBan}" : $"Dat coc {don.MaDatBan}";

            return Ok(new
            {
                cheDoTest = taiKhoan.CheDoDemo,
                maDatBan = don.MaDatBan,
                soTaiKhoan = taiKhoan.SoTaiKhoan,
                nganHang = taiKhoan.TenNganHang,
                chuTaiKhoan = taiKhoan.TenChuTaiKhoan,
                soTien = don.TienCoc,
                hanCocLuc = hanCoc.HasValue ? new DateTimeOffset(hanCoc.Value) : (DateTimeOffset?)null,
                noiDung,
                qrUrl = taiKhoan.TaoLienKet(don.TienCoc, noiDung)
            });
        }

        [HttpPost("bao-da-chuyen-coc")]
        [Authorize]
        public async Task<IActionResult> BaoDaChuyenCoc([FromBody] QRDto dto)
        {
            int taiKhoanId = AuthHelper.LayUserId(Request);
            if (taiKhoanId <= 0)
                return Unauthorized(new { thongBao = "Vui lòng đăng nhập để báo đã chuyển cọc!" });
            if (string.IsNullOrWhiteSpace(dto.MaDatBan))
                return BadRequest(new { thongBao = "Mã đặt bàn không được để trống!" });

            var thongTinDon = await _db.DonDatBans
                .Where(d => d.MaDatBan == dto.MaDatBan.Trim() && d.TaiKhoanId == taiKhoanId)
                .Select(d => new { d.Id, d.BanAnId })
                .FirstOrDefaultAsync();
            if (thongTinDon == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn của bạn!" });

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _db.KhoaDatBanAsync(thongTinDon.BanAnId))
                return Conflict(new { thongBao = "Bàn đang được xử lý bởi thao tác khác. Vui lòng thử lại sau giây lát!" });

            var don = await _db.DonDatBans.FindAsync(thongTinDon.Id);
            if (don == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn của bạn!" });
            if (don.TrangThai == "DaHuy")
                return Conflict(new { thongBao = don.TrangThaiCoc == ThoiHanCoc.HetHan
                    ? ThoiHanCoc.ThongBaoHetHan : "Đơn đặt bàn này đã bị hủy!" });
            if (don.TrangThaiCoc == "DaThanhToan")
                return Ok(new { thongBao = "Khoản cọc của đơn này đã được xác nhận!" });

            if (ThoiHanCoc.LaDonDemo(don))
                return Conflict(new { thongBao = "Đơn VietQR demo không nhận thông báo chuyển cọc." });
            if (CauHinhVietQr.LayTaiKhoanDaLuu(don) == null)
                return Conflict(new { thongBao = CauHinhVietQr.ThongBaoThieuThongTinDon });

            var hienTai = DateTime.Now;
            var hanCoc = ThoiHanCoc.HanCoc(don);
            if (hanCoc == null || hanCoc <= hienTai)
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoHetHan });
            const string daNhanThongBao = "Nhà hàng đã nhận thông báo. Nếu cọc chưa được xác nhận trước hạn, bàn sẽ được nhả khi hết hạn giữ bàn.";
            if (don.TrangThaiCoc == ThoiHanCoc.ChoDoiSoat)
                return Ok(new { thongBao = daNhanThongBao });
            if (await CoDonTrungLichAsync(don, hienTai))
                return Conflict(new { thongBao = "Bàn đã có lịch đặt khác trong cùng khung giờ. Vui lòng liên hệ nhà hàng để đối soát!" });

            don.TrangThaiCoc = ThoiHanCoc.ChoDoiSoat;
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { thongBao = daNhanThongBao });
        }

        // POST /api/ThanhToan/xac-nhan-coc/{id}
        [HttpPost("xac-nhan-coc/{id}")]
        [Authorize]
        public async Task<IActionResult> XacNhanCoc(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] XacNhanCocDto? dto)
        {
            if (!AuthHelper.LaStaff(Request))
                return StatusCode(403, new { thongBao = "Chỉ Nhân viên và Quản trị viên mới có quyền xác nhận cọc!" });

            var banAnId = await _db.DonDatBans
                .Where(d => d.Id == id)
                .Select(d => (int?)d.BanAnId)
                .FirstOrDefaultAsync();
            if (banAnId == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn!" });

            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            if (!await _db.KhoaDatBanAsync(banAnId.Value))
                return StatusCode(409, new { thongBao = "Bàn đang được xử lý bởi thao tác khác. Vui lòng thử lại sau giây lát!" });

            var don = await _db.DonDatBans.FindAsync(id);
            if (don == null)
                return NotFound(new { thongBao = "Không tìm thấy đơn đặt bàn!" });

            if (don.TrangThaiCoc == "DaThanhToan")
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã được xác nhận thanh toán cọc trước đó!" });

            var loi = await ApDungXacNhanCocAsync(don, dto?.GioChuyenKhoan?.LocalDateTime);
            if (loi != null) return loi;

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new
            {
                thongBao = "Xác nhận tiền cọc thành công!",
                id = don.Id,
                maDatBan = don.MaDatBan,
                trangThaiCoc = don.TrangThaiCoc,
                trangThai = don.TrangThai
            });
        }

        // Gọi sau khi đã khóa bàn để việc kiểm tra lịch và xác nhận cọc cùng nằm trong transaction.
        private async Task<IActionResult?> ApDungXacNhanCocAsync(DonDatBan don, DateTime? gioChuyenKhoan)
        {
            if (ThoiHanCoc.LaDonDemo(don))
                return Conflict(new { thongBao = "Không thể ghi nhận cọc cho đơn VietQR demo." });
            if (ThoiHanCoc.CanPhanLoaiCoc(don))
                return Conflict(new { thongBao = ThoiHanCoc.ThongBaoChuaPhanLoai });

            var hienTai = DateTime.Now;
            bool khoiPhuc = ThoiHanCoc.KhoiPhucSauHetHan(don, hienTai);
            if (don.TrangThai == "DaHuy" && !khoiPhuc)
                return BadRequest(new { thongBao = "Đơn đặt bàn này đã bị hủy, không thể xác nhận cọc!" });
            if (don.TienCoc <= 0)
                return BadRequest(new { thongBao = "Đơn đặt bàn này không có tiền cọc để xác nhận!" });

            if (ThoiHanCoc.CanKiemTraGioChuyen(don, hienTai))
            {
                if (gioChuyenKhoan == null)
                    return Conflict(new { maLoi = "can-gio-chuyen-khoan", thongBao = "Vui lòng nhập giờ chuyển khoản trên sao kê để đối soát!" });
                if (!ThoiHanCoc.ChuyenDungHan(don, gioChuyenKhoan.Value, hienTai))
                    return Conflict(new { thongBao = "Giờ chuyển khoản trên sao kê nằm ngoài hạn giữ bàn. Vui lòng xử lý khoản cọc riêng!" });
            }

            var ban = await _db.BanAns.FindAsync(don.BanAnId);
            if (khoiPhuc)
            {
                var gioNhaHang = LichDatBan.GioHienTai();
                if (don.NgayDen <= gioNhaHang || ban == null || ban.TrangThai == "BaoDuong" ||
                    ban.SucChua < don.SoNguoi || !await LichDatBan.LoaiBanDangPhucVu(_db, _db.BanAns, don.NgayDen, gioNhaHang)
                        .AnyAsync(b => b.Id == don.BanAnId))
                    return Conflict(new { thongBao = "Bàn hoặc giờ đặt không còn khả dụng để khôi phục đơn. Vui lòng xử lý khoản cọc riêng!" });
            }

            bool xacNhanLich = khoiPhuc || don.TrangThai == "ChoDuyet";
            if (xacNhanLich && await CoDonTrungLichAsync(don, hienTai))
                return Conflict(new { thongBao = "Bàn đã có đơn khác trong cùng khung giờ. Vui lòng xử lý khoản cọc riêng!" });

            don.TrangThaiCoc = "DaThanhToan";
            if (xacNhanLich) don.TrangThai = "DaXacNhan";
            if (ban != null && ban.TrangThai == "Trong") ban.TrangThai = "DaDat";

            return null;
        }

        private Task<bool> CoDonTrungLichAsync(DonDatBan don, DateTime hienTai) =>
            LichDatBan.TimDonTrungLich(_db.DonDatBans, don.NgayDen, hienTai)
                .AnyAsync(d => d.Id != don.Id && d.BanAnId == don.BanAnId);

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
    public class QRDto { public string MaDatBan { get; set; } = ""; }
    public class XacNhanCocDto { public DateTimeOffset? GioChuyenKhoan { get; set; } }
}
