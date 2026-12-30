namespace RestaurantApi.Models
{
    public class YeuCauDatBan
    {
        public int NguoiGuiId { get; set; }
        public Guid Khoa { get; set; }
        public int? DonDatBanId { get; set; }
        public bool DaHuy { get; set; }
    }
}
