using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Models;

namespace RestaurantApi.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<TaiKhoan> TaiKhoans { get; set; }
        public DbSet<BanAn> BanAns { get; set; }
        public DbSet<MonAn> MonAns { get; set; }
        public DbSet<DonDatBan> DonDatBans { get; set; }
        public DbSet<ChiTietDatMon> ChiTietDatMons { get; set; }
        public DbSet<YeuCauDatBan> YeuCauDatBans { get; set; }

        // Gọi trong transaction để khóa bàn cho đến khi lưu hoặc hủy thao tác.
        public Task<bool> KhoaDatBanAsync(int banAnId, CancellationToken cancellationToken = default) =>
            KhoaTaiNguyenAsync($"DatBan_Ban_{banAnId}", cancellationToken);

        public Task<bool> KhoaYeuCauDatBanAsync(int nguoiGuiId, Guid khoa) =>
            KhoaTaiNguyenAsync($"DatBan_YeuCau_{nguoiGuiId}_{khoa:N}", CancellationToken.None);

        private async Task<bool> KhoaTaiNguyenAsync(string taiNguyenKhoa, CancellationToken cancellationToken)
        {
            var ketQua = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
            var taiNguyen = new SqlParameter("@Resource", SqlDbType.NVarChar, 255) { Value = taiNguyenKhoa };

            await Database.ExecuteSqlRawAsync(
                "EXEC @Result = sp_getapplock @Resource = @Resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000",
                new object[] { ketQua, taiNguyen }, cancellationToken);

            return ketQua.Value is int maKetQua && maKetQua >= 0;
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TaiKhoan>().ToTable("TaiKhoan");
            modelBuilder.Entity<BanAn>().ToTable("BanAn");
            modelBuilder.Entity<MonAn>().ToTable("MonAn");
            modelBuilder.Entity<DonDatBan>().ToTable("DonDatBan");
            modelBuilder.Entity<ChiTietDatMon>().ToTable("ChiTietDatMon");
            modelBuilder.Entity<YeuCauDatBan>().ToTable("YeuCauDatBan").HasKey(x => new { x.NguoiGuiId, x.Khoa });
            modelBuilder.Entity<YeuCauDatBan>().HasOne<DonDatBan>().WithMany()
                .HasForeignKey(x => x.DonDatBanId).OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<BanAn>().Property(b => b.TienCoc).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<MonAn>().Property(m => m.Gia).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<MonAn>().Property(m => m.NgayPhucVu).HasColumnType("date");
            modelBuilder.Entity<DonDatBan>().Property(d => d.TienCoc).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<ChiTietDatMon>().Property(c => c.DonGia).HasColumnType("decimal(18,2)");
        }
    }
}
