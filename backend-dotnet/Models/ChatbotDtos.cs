namespace RestaurantApi.Models
{
    public class ChatHistoryMessageDto
    {
        public string Role { get; set; } = "user"; // "user" hoặc "model"
        public string Text { get; set; } = "";
    }

    public class ChatbotRequestDto
    {
        public string Message { get; set; } = "";
        public List<ChatHistoryMessageDto>? History { get; set; }
    }

    public class ChatbotDishCardDto
    {
        public int Id { get; set; }
        public string TenMon { get; set; } = "";
        public string DanhMuc { get; set; } = "";
        public string DanhMucTen { get; set; } = "";
        public decimal Gia { get; set; }
        public string Hinh { get; set; } = "";
        public string MoTa { get; set; } = "";
        public bool NoiBat { get; set; }
        public bool ConHang { get; set; }
    }

    public class ChatbotTableCardDto
    {
        public int Id { get; set; }
        public string MaBan { get; set; } = "";
        public string TenBan { get; set; } = "";
        public string Loai { get; set; } = "";
        public string KhuVucTen { get; set; } = "";
        public int SucChua { get; set; }
        public decimal TienCoc { get; set; }
        public string Hinh { get; set; } = "";
        public string MoTa { get; set; } = "";
    }

    public class ChatbotBookingContextDto
    {
        public string? Ngay { get; set; }
        public string? Gio { get; set; }
        public int? SoNguoi { get; set; }
        public string? KhuVuc { get; set; }
    }

    public class ChatbotResponseDto
    {
        public string Reply { get; set; } = "";
        public string Intent { get; set; } = "general_info";
        public List<ChatbotDishCardDto> Dishes { get; set; } = new();
        public List<ChatbotTableCardDto> Tables { get; set; } = new();
        public ChatbotBookingContextDto? BookingContext { get; set; }
        public decimal? EstimatedTotal { get; set; }
        public List<string> Sources { get; set; } = new();
        public List<string> ToolsCalled { get; set; } = new();
        public List<string> Suggestions { get; set; } = new();
        public bool UsedLiveDatabase { get; set; }
        public bool UsedHybridRag { get; set; } = true;
        public string? ErrorCode { get; set; }
    }
}
