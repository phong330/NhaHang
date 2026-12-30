using System.Data;
using Microsoft.EntityFrameworkCore;
using RestaurantApi.Data;

namespace RestaurantApi.Services
{
    internal sealed class HuyDonCocHetHanService(
        IServiceScopeFactory scopeFactory,
        ILogger<HuyDonCocHetHanService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
            do
            {
                try
                {
                    await HuyDonHetHanAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Không thể xử lý đơn hết hạn cọc. Tác vụ sẽ thử lại ở lượt kế tiếp.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }

        private async Task HuyDonHetHanAsync(CancellationToken cancellationToken)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var banAnIds = await ThoiHanCoc.TimDonHetHan(db.DonDatBans, DateTime.Now)
                .Select(d => d.BanAnId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var banAnId in banAnIds)
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
                if (!await db.KhoaDatBanAsync(banAnId, cancellationToken))
                    continue;

                var hienTai = DateTime.Now;
                var donHetHan = ThoiHanCoc.TimDonHetHan(db.DonDatBans, hienTai).Where(d => d.BanAnId == banAnId);
                await donHetHan.Where(d => d.VietQrDemo == true || (d.VietQrDemo == null && d.TienCoc > 0))
                    .ExecuteUpdateAsync(d => d.SetProperty(x => x.TrangThai, "DaHuy")
                        .SetProperty(x => x.TrangThaiCoc, ThoiHanCoc.HetHan), cancellationToken);

                var soDonDaHuy = await ThoiHanCoc.LocDonThat(donHetHan)
                    .ExecuteUpdateAsync(d => d.SetProperty(x => x.TrangThai, "DaHuy")
                        .SetProperty(x => x.TrangThaiCoc, ThoiHanCoc.HetHan), cancellationToken);

                if (soDonDaHuy > 0)
                {
                    var donConGiuBan = LichDatBan.DonGiuBanHienTai(db, LichDatBan.GioHienTai(), hienTai);
                    await db.BanAns
                        .Where(b => b.Id == banAnId && b.TrangThai == "DaDat" && !donConGiuBan.Any(d => d.BanAnId == b.Id))
                        .ExecuteUpdateAsync(b => b.SetProperty(x => x.TrangThai, "Trong"), cancellationToken);
                }

                await tx.CommitAsync(cancellationToken);
            }
        }
    }
}
