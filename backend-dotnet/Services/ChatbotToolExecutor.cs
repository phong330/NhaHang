using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;
using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    public class ToolExecutionResult
    {
        public string FunctionName { get; set; } = "";
        public object ResponsePayload { get; set; } = new { };
        public List<ChatbotDishCardDto> DishCards { get; set; } = new();
        public string? SourceLabel { get; set; }
        public string StatusMessage { get; set; } = "";
    }

    /// <summary>
    /// Thực thi các hàm Function Calling được Gemini yêu cầu.
    /// Chỉ thực hiện truy vấn ĐỌC (AsNoTracking) trên SQL Server, tuyệt đối không ghi/xóa/tự xác nhận đơn.
    /// </summary>
    public class ChatbotToolExecutor
    {
        private readonly AppDbContext _db;
        private readonly ILogger<ChatbotToolExecutor> _logger;

        public ChatbotToolExecutor(AppDbContext db, ILogger<ChatbotToolExecutor> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>
        /// Khai báo danh sách tools (Function Declarations) gửi sang Gemini API.
        /// </summary>
        public static object[] GetGeminiToolDeclarations()
        {
            return new object[]
            {
                new
                {
                    functionDeclarations = new object[]
                    {
                        new
                        {
                            name = "search_menu",
                            description = "Tra cứu món ăn thực tế từ SQL Server của Nhà hàng Phương Nam theo từ khóa, danh mục, giá tối đa hoặc món nổi bật. Luôn gọi hàm này khi khách hỏi món ăn, giá tiền, danh mục hoặc sở thích ẩm thực.",
                            parameters = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    keyword = new
                                    {
                                        type = "STRING",
                                        description = "Từ khóa tên món, nguyên liệu hoặc hương vị (ví dụ: tôm, lẩu, hải sản, bò, chay, trà)."
                                    },
                                    category = new
                                    {
                                        type = "STRING",
                                        description = "Mã danh mục: KhaiVi, MonChinh, HaiSan, MonChay, DoUong, TrangMieng."
                                    },
                                    maxPrice = new
                                    {
                                        type = "NUMBER",
                                        description = "Giá tối đa mỗi món (VNĐ), ví dụ 200000."
                                    },
                                    featuredOnly = new
                                    {
                                        type = "BOOLEAN",
                                        description = "Chỉ lấy các món nổi bật (true/false)."
                                    },
                                    limit = new
                                    {
                                        type = "INTEGER",
                                        description = "Số món tối đa trả về (mặc định 6, tối đa 10)."
                                    }
                                }
                            }
                        },
                        new
                        {
                            name = "get_menu_categories",
                            description = "Lấy tổng quan các danh mục món ăn hiện có trong SQL Server (số lượng món, khoảng giá thấp nhất - cao nhất mỗi danh mục).",
                            parameters = new
                            {
                                type = "OBJECT",
                                properties = new { }
                            }
                        },
                        new
                        {
                            name = "suggest_menu_by_budget",
                            description = "Gợi ý combo thực đơn cân đối (khai vị, món chính/hải sản/chay, đồ uống hoặc tráng miệng) theo số lượng khách, tổng ngân sách (VNĐ) và sở thích dựa trên giá thực tế từ SQL Server.",
                            parameters = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    guestCount = new
                                    {
                                        type = "INTEGER",
                                        description = "Số lượng khách (ví dụ: 2, 4, 6, 8)."
                                    },
                                    budgetVnd = new
                                    {
                                        type = "NUMBER",
                                        description = "Tổng ngân sách dự kiến bằng VNĐ (ví dụ: 800000 cho 800k, 1500000 cho 1.5 triệu)."
                                    },
                                    preference = new
                                    {
                                        type = "STRING",
                                        description = "Sở thích ăn uống nếu có (ví dụ: hải sản, món chay, lẩu, cay, gia đình, ít cay)."
                                    }
                                },
                                required = new[] { "guestCount", "budgetVnd" }
                            }
                        },
                        new
                        {
                            name = "check_table_availability",
                            description = "Kiểm tra danh sách bàn ăn còn trống thực tế trong SQL Server theo ngày, giờ và số lượng khách (áp dụng đúng logic giữ bàn khung 2 tiếng, loại trừ bàn bảo trì và bàn đã có đơn). Chỉ gọi khi biết ngày và giờ, hoặc để lấy tổng quan khu vực bàn.",
                            parameters = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    date = new
                                    {
                                        type = "STRING",
                                        description = "Ngày đến định dạng YYYY-MM-DD (ví dụ: 2026-12-25). Nếu khách nói 'hôm nay' hoặc 'ngày mai', hãy tự quy đổi theo ngày hiện tại hệ thống."
                                    },
                                    time = new
                                    {
                                        type = "STRING",
                                        description = "Giờ đến định dạng HH:mm theo hệ 24 giờ (ví dụ: 19:00, 12:00)."
                                    },
                                    guestCount = new
                                    {
                                        type = "INTEGER",
                                        description = "Số lượng khách (mặc định 2 nếu khách chưa nêu)."
                                    },
                                    area = new
                                    {
                                        type = "STRING",
                                        description = "Khu vực mong muốn nếu có: KhuA, KhuB hoặc VIP."
                                    }
                                }
                            }
                        }
                    }
                }
            };
        }

        public static string GetStatusTextForTool(string functionName) => functionName switch
        {
            "search_menu" => "Đang tra cứu thực đơn thực tế từ SQL Server...",
            "get_menu_categories" => "Đang tổng hợp danh mục món ăn...",
            "suggest_menu_by_budget" => "Đang tính toán thực đơn tối ưu theo ngân sách...",
            "check_table_availability" => "Đang kiểm tra lịch bàn trống trực tiếp...",
            _ => "Đang truy xuất dữ liệu nhà hàng..."
        };

        public async Task<ToolExecutionResult> ExecuteAsync(string functionName, JsonElement args, CancellationToken ct = default)
        {
            _logger.LogInformation("Gemini Function Calling -> {Function}", functionName);

            return functionName switch
            {
                "search_menu" => await SearchMenuAsync(args, ct),
                "get_menu_categories" => await GetMenuCategoriesAsync(ct),
                "suggest_menu_by_budget" => await SuggestMenuByBudgetAsync(args, ct),
                "check_table_availability" => await CheckTableAvailabilityAsync(args, ct),
                _ => new ToolExecutionResult
                {
                    FunctionName = functionName,
                    ResponsePayload = new { error = $"Hàm '{functionName}' không được hỗ trợ." }
                }
            };
        }

        private async Task<ToolExecutionResult> SearchMenuAsync(JsonElement args, CancellationToken ct)
        {
            var keyword = GetStringArg(args, "keyword");
            var category = NormalizeCategoryArg(GetStringArg(args, "category"));
            var maxPrice = GetDecimalArg(args, "maxPrice");
            var featuredOnly = GetBoolArg(args, "featuredOnly");
            var limit = Math.Clamp(GetIntArg(args, "limit") ?? 6, 1, 10);

            var allDishes = await _db.MonAns
                .AsNoTracking()
                .OrderByDescending(m => m.ConHang)
                .ThenByDescending(m => m.NoiBat)
                .ThenBy(m => m.Gia)
                .ToListAsync(ct);

            IEnumerable<MonAn> query = allDishes;

            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(m => string.Equals(m.DanhMuc, category, StringComparison.OrdinalIgnoreCase));
            }

            if (featuredOnly == true)
            {
                query = query.Where(m => m.NoiBat);
            }

            if (maxPrice.HasValue && maxPrice.Value > 0)
            {
                query = query.Where(m => m.Gia <= maxPrice.Value);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var normKw = NormalizeText(keyword);
                var tokens = normKw.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => t.Length > 1).ToList();

                var scored = query
                    .Select(m =>
                    {
                        var normName = NormalizeText(m.TenMon);
                        var normDesc = NormalizeText(m.MoTa);
                        var normCat = NormalizeText(MapCategoryName(m.DanhMuc));
                        int score = 0;
                        if (normName.Contains(normKw)) score += 10;
                        if (normCat.Contains(normKw)) score += 7;
                        if (normDesc.Contains(normKw)) score += 5;
                        foreach (var t in tokens)
                        {
                            if (normName.Contains(t)) score += 3;
                            if (normCat.Contains(t)) score += 2;
                            if (normDesc.Contains(t)) score += 1;
                        }
                        return new { Dish = m, Score = score };
                    })
                    .Where(x => x.Score > 0)
                    .OrderByDescending(x => x.Score)
                    .ThenByDescending(x => x.Dish.NoiBat)
                    .ThenBy(x => x.Dish.Gia)
                    .Select(x => x.Dish);

                query = scored;
            }

            var matched = query.Take(limit).ToList();

            var cards = matched.Select(ToDishCard).ToList();

            return new ToolExecutionResult
            {
                FunctionName = "search_menu",
                SourceLabel = "Tra cứu Thực đơn SQL Server (Function Calling)",
                StatusMessage = GetStatusTextForTool("search_menu"),
                DishCards = cards,
                ResponsePayload = new
                {
                    tongSoMonTrongHeThong = allDishes.Count,
                    soKetQua = matched.Count,
                    boLoc = new { keyword, category, maxPrice, featuredOnly },
                    monAn = matched.Select(m => new
                    {
                        id = m.Id,
                        tenMon = m.TenMon,
                        danhMuc = MapCategoryName(m.DanhMuc),
                        giaVnd = m.Gia,
                        conHang = m.ConHang,
                        noiBat = m.NoiBat,
                        moTa = m.MoTa
                    })
                }
            };
        }

        private async Task<ToolExecutionResult> GetMenuCategoriesAsync(CancellationToken ct)
        {
            var dishes = await _db.MonAns.AsNoTracking().ToListAsync(ct);

            var groups = dishes
                .GroupBy(m => m.DanhMuc)
                .Select(g => new
                {
                    maDanhMuc = g.Key,
                    tenDanhMuc = MapCategoryName(g.Key),
                    tongSoMon = g.Count(),
                    soMonConHang = g.Count(x => x.ConHang),
                    giaThapNhat = g.Min(x => x.Gia),
                    giaCaoNhat = g.Max(x => x.Gia),
                    monNoiBat = g.Where(x => x.NoiBat && x.ConHang).Take(2).Select(x => $"{x.TenMon} ({x.Gia:N0}đ)").ToList()
                })
                .ToList();

            var featuredCards = dishes
                .Where(m => m.NoiBat && m.ConHang)
                .OrderBy(m => m.Gia)
                .Take(4)
                .Select(ToDishCard)
                .ToList();

            return new ToolExecutionResult
            {
                FunctionName = "get_menu_categories",
                SourceLabel = "Danh mục Thực đơn SQL Server (Function Calling)",
                StatusMessage = GetStatusTextForTool("get_menu_categories"),
                DishCards = featuredCards,
                ResponsePayload = new
                {
                    tongSoMon = dishes.Count,
                    danhMuc = groups
                }
            };
        }

        private async Task<ToolExecutionResult> SuggestMenuByBudgetAsync(JsonElement args, CancellationToken ct)
        {
            var guests = Math.Clamp(GetIntArg(args, "guestCount") ?? 4, 1, 30);
            var budget = GetDecimalArg(args, "budgetVnd") ?? (guests * 200000m);
            if (budget > 0 && budget < 10000) budget *= 1000m; // Phòng trường hợp truyền 800 thay vì 800000
            var preference = GetStringArg(args, "preference") ?? "";
            var normPref = NormalizeText(preference);

            var availableDishes = await _db.MonAns
                .AsNoTracking()
                .Where(m => m.ConHang)
                .OrderByDescending(m => m.NoiBat)
                .ThenBy(m => m.Gia)
                .ToListAsync(ct);

            bool prefersVeg = normPref.Contains("chay");
            bool prefersSeafood = normPref.Contains("hai san") || normPref.Contains("tom") || normPref.Contains("ca") || normPref.Contains("muc");
            bool prefersHotpot = normPref.Contains("lau");

            var selected = new List<MonAn>();
            decimal remaining = budget;

            void TryPick(IEnumerable<MonAn> candidates, int count)
            {
                foreach (var dish in candidates)
                {
                    if (count <= 0) break;
                    if (selected.Any(s => s.Id == dish.Id)) continue;
                    if (dish.Gia <= remaining)
                    {
                        selected.Add(dish);
                        remaining -= dish.Gia;
                        count--;
                    }
                }
            }

            if (prefersVeg)
            {
                TryPick(availableDishes.Where(m => m.DanhMuc == "MonChay"), Math.Clamp(guests / 2 + 1, 2, 4));
                TryPick(availableDishes.Where(m => m.DanhMuc == "DoUong"), 1);
                TryPick(availableDishes.Where(m => m.DanhMuc == "TrangMieng"), 1);
            }
            else
            {
                // 1. Khai vị (1 món)
                TryPick(availableDishes.Where(m => m.DanhMuc == "KhaiVi" && m.Gia <= budget * 0.25m), 1);

                // 2. Ưu tiên lẩu hoặc hải sản nếu khách thích
                if (prefersHotpot)
                {
                    TryPick(availableDishes.Where(m => NormalizeText(m.TenMon).Contains("lau")), 1);
                }

                if (prefersSeafood)
                {
                    TryPick(availableDishes.Where(m => m.DanhMuc == "HaiSan"), guests >= 4 ? 2 : 1);
                }

                // 3. Món chính / Hải sản chính
                int mainTarget = guests <= 2 ? 2 : (guests <= 4 ? 3 : 4);
                var mainPool = availableDishes
                    .Where(m => m.DanhMuc == "MonChinh" || m.DanhMuc == "HaiSan")
                    .OrderByDescending(m => m.NoiBat)
                    .ThenBy(m => Math.Abs((double)(m.Gia - (remaining / Math.Max(1, mainTarget)))));

                TryPick(mainPool, Math.Max(1, mainTarget - selected.Count(s => s.DanhMuc == "MonChinh" || s.DanhMuc == "HaiSan")));

                // 4. Đồ uống hoặc Tráng miệng nếu còn ngân sách
                TryPick(availableDishes.Where(m => m.DanhMuc == "TrangMieng"), 1);
                TryPick(availableDishes.Where(m => m.DanhMuc == "DoUong"), 1);
            }

            // Nếu ngân sách quá nhỏ không chọn được theo cơ cấu, lấy các món rẻ nhất phù hợp
            if (selected.Count == 0)
            {
                TryPick(availableDishes.OrderBy(m => m.Gia), 3);
            }

            var total = selected.Sum(s => s.Gia);
            var cards = selected.Select(ToDishCard).ToList();

            return new ToolExecutionResult
            {
                FunctionName = "suggest_menu_by_budget",
                SourceLabel = "Gợi ý Thực đơn theo ngân sách SQL Server (Function Calling)",
                StatusMessage = GetStatusTextForTool("suggest_menu_by_budget"),
                DishCards = cards,
                ResponsePayload = new
                {
                    soKhach = guests,
                    nganSachVnd = budget,
                    soThich = preference,
                    tongTienGoiY = total,
                    conDuNganSach = Math.Max(0, budget - total),
                    chiPhiTrungBinhMoiNguoi = guests > 0 ? Math.Round(total / guests, 0) : total,
                    danhSachMonGoiY = selected.Select(m => new
                    {
                        id = m.Id,
                        tenMon = m.TenMon,
                        danhMuc = MapCategoryName(m.DanhMuc),
                        giaVnd = m.Gia,
                        moTa = m.MoTa
                    })
                }
            };
        }

        private async Task<ToolExecutionResult> CheckTableAvailabilityAsync(JsonElement args, CancellationToken ct)
        {
            var dateStr = GetStringArg(args, "date");
            var timeStr = GetStringArg(args, "time");
            var guests = Math.Clamp(GetIntArg(args, "guestCount") ?? 2, 1, 50);
            var area = NormalizeAreaArg(GetStringArg(args, "area"));

            var allTables = await _db.BanAns
                .AsNoTracking()
                .OrderBy(b => b.SucChua)
                .ThenBy(b => b.Id)
                .ToListAsync(ct);

            bool hasDate = DateTime.TryParseExact(dateStr, new[] { "yyyy-MM-dd", "dd/MM/yyyy", "dd-MM-yyyy" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate);
            bool hasTime = TimeSpan.TryParse(timeStr, out var parsedTime);

            if (!hasDate || !hasTime)
            {
                var summary = allTables
                    .Where(b => b.TrangThai != "BaoDuong")
                    .GroupBy(b => b.Loai)
                    .Select(g => new
                    {
                        khuVuc = MapTableArea(g.Key),
                        soBan = g.Count(),
                        sucChuaTu = g.Min(x => x.SucChua),
                        sucChuaDen = g.Max(x => x.SucChua),
                        tienCocTu = g.Min(x => x.TienCoc),
                        tienCocDen = g.Max(x => x.TienCoc)
                    }).ToList();

                return new ToolExecutionResult
                {
                    FunctionName = "check_table_availability",
                    SourceLabel = "Thông tin Bàn ăn SQL Server (Function Calling)",
                    StatusMessage = GetStatusTextForTool("check_table_availability"),
                    ResponsePayload = new
                    {
                        thieuThongTin = true,
                        thongBao = "Cần ngày và giờ cụ thể để kiểm tra chính xác bàn trống theo khung 2 tiếng.",
                        tongQuanKhuVuc = summary
                    }
                };
            }

            var ngayDen = parsedDate.Date.Add(parsedTime);
            if (ngayDen.Date < DateTime.Today || ngayDen < DateTime.Now.AddMinutes(-5))
            {
                return new ToolExecutionResult
                {
                    FunctionName = "check_table_availability",
                    SourceLabel = "Kiểm tra Bàn trống SQL Server (Function Calling)",
                    StatusMessage = GetStatusTextForTool("check_table_availability"),
                    ResponsePayload = new
                    {
                        hopLe = false,
                        thongBao = $"Thời điểm {ngayDen:dd/MM/yyyy HH:mm} nằm trong quá khứ. Hệ thống không nhận đặt bàn cho thời gian đã qua."
                    }
                };
            }

            // Đúng logic block 2 tiếng của BanAnController.LayBanConTrong
            var gioKetThuc = ngayDen.AddHours(2);
            var banDaDatIds = await _db.DonDatBans
                .AsNoTracking()
                .Where(d =>
                    d.TrangThai != "DaHuy" &&
                    d.TrangThai != "HoanThanh" &&
                    d.NgayDen < gioKetThuc &&
                    d.NgayDen.AddHours(2) > ngayDen)
                .Select(d => d.BanAnId)
                .Distinct()
                .ToListAsync(ct);

            var available = allTables
                .Where(b => !banDaDatIds.Contains(b.Id) && b.TrangThai != "BaoDuong" && b.SucChua >= guests)
                .Where(b => string.IsNullOrEmpty(area) || string.Equals(b.Loai, area, StringComparison.OrdinalIgnoreCase))
                .ToList();

            return new ToolExecutionResult
            {
                FunctionName = "check_table_availability",
                SourceLabel = "Kiểm tra Bàn trống trực tiếp SQL Server (Function Calling)",
                StatusMessage = GetStatusTextForTool("check_table_availability"),
                ResponsePayload = new
                {
                    hopLe = true,
                    ngayGio = ngayDen.ToString("dd/MM/yyyy HH:mm"),
                    soKhach = guests,
                    khuVucLoc = string.IsNullOrEmpty(area) ? "Tất cả" : MapTableArea(area),
                    soBanConTrong = available.Count,
                    danhSachBanTrong = available.Select(b => new
                    {
                        tenBan = b.TenBan,
                        khuVuc = MapTableArea(b.Loai),
                        sucChua = b.SucChua,
                        tienCocVnd = b.TienCoc,
                        moTa = b.MoTa
                    })
                }
            };
        }

        private static ChatbotDishCardDto ToDishCard(MonAn m) => new()
        {
            Id = m.Id,
            TenMon = m.TenMon,
            DanhMuc = m.DanhMuc,
            DanhMucTen = MapCategoryName(m.DanhMuc),
            Gia = m.Gia,
            Hinh = m.Hinh,
            MoTa = m.MoTa,
            NoiBat = m.NoiBat,
            ConHang = m.ConHang
        };

        private static string? GetStringArg(JsonElement args, string name)
        {
            if (args.ValueKind != JsonValueKind.Object) return null;
            if (!args.TryGetProperty(name, out var prop)) return null;
            return prop.ValueKind == JsonValueKind.String ? prop.GetString()?.Trim() : prop.ToString();
        }

        private static int? GetIntArg(JsonElement args, string name)
        {
            if (args.ValueKind != JsonValueKind.Object) return null;
            if (!args.TryGetProperty(name, out var prop)) return null;
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out var val)) return val;
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out var d)) return (int)Math.Round(d);
            if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out var parsed)) return parsed;
            return null;
        }

        private static decimal? GetDecimalArg(JsonElement args, string name)
        {
            if (args.ValueKind != JsonValueKind.Object) return null;
            if (!args.TryGetProperty(name, out var prop)) return null;
            if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDecimal(out var val)) return val;
            if (prop.ValueKind == JsonValueKind.String && decimal.TryParse(prop.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)) return parsed;
            return null;
        }

        private static bool? GetBoolArg(JsonElement args, string name)
        {
            if (args.ValueKind != JsonValueKind.Object) return null;
            if (!args.TryGetProperty(name, out var prop)) return null;
            if (prop.ValueKind == JsonValueKind.True) return true;
            if (prop.ValueKind == JsonValueKind.False) return false;
            return null;
        }

        private static string? NormalizeCategoryArg(string? cat)
        {
            if (string.IsNullOrWhiteSpace(cat)) return null;
            var n = NormalizeText(cat).Replace(" ", "");
            return n switch
            {
                "khaivi" => "KhaiVi",
                "monchinh" => "MonChinh",
                "haisan" => "HaiSan",
                "monchay" or "chay" => "MonChay",
                "douong" or "thucuong" => "DoUong",
                "trangmieng" => "TrangMieng",
                _ => null
            };
        }

        private static string? NormalizeAreaArg(string? area)
        {
            if (string.IsNullOrWhiteSpace(area)) return null;
            var n = NormalizeText(area).Replace(" ", "");
            if (n.Contains("vip")) return "VIP";
            if (n.Contains("khub") || n.Contains("sanvuon") || n.Contains("ngoaitroi")) return "KhuB";
            if (n.Contains("khua") || n.Contains("phongthuong")) return "KhuA";
            return null;
        }

        public static string MapCategoryName(string? danhMuc) => danhMuc switch
        {
            "KhaiVi" => "Khai vị",
            "MonChinh" => "Món chính",
            "HaiSan" => "Hải sản",
            "MonChay" => "Món chay",
            "DoUong" => "Đồ uống",
            "TrangMieng" => "Tráng miệng",
            _ => danhMuc ?? "Khác"
        };

        public static string MapTableArea(string? loai) => loai switch
        {
            "KhuA" => "Khu vực A (Phòng thường)",
            "KhuB" => "Khu vực B (Sân vườn)",
            "VIP" => "Khu VIP (Phòng riêng)",
            _ => loai ?? "Khu vực chung"
        };

        public static string NormalizeText(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";
            var formD = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in formD)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c == 'đ' ? 'd' : c);
                }
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
