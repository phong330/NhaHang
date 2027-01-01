using System.IO.Compression;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using RestaurantApi.Data;
using RestaurantApi.Services;

bool nangCapTaiKhoan = args.Contains(BaoTriTaiKhoan.LenhNangCap, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != BaoTriTaiKhoan.LenhNangCap).ToArray());

builder.Services.AddControllers();
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Where(m => m != "text/event-stream");
});
builder.Services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme)
    .AddBearerToken(options => options.BearerTokenExpiration = TimeSpan.FromHours(8));
builder.Services.AddAuthorization();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("NhaHangDb")
    ));
builder.Services.AddHttpClient("GeminiClient", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<GeminiService>();
builder.Services.AddScoped<ChatbotToolExecutor>();
builder.Services.AddScoped<RagService>();
builder.Services.AddHostedService<HuyDonCocHetHanService>();
builder.Services.AddCors(opt =>
    opt.AddPolicy("ChoPhepAngular", p =>
        p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
if (nangCapTaiKhoan)
{
    await using var scope = app.Services.CreateAsyncScope();
    await BaoTriTaiKhoan.NangCapAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), app.Configuration);
    return;
}

app.UseResponseCompression();
app.UseCors("ChoPhepAngular");
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Json(new
{
    thongBao = "Backend Nhà Hàng Phương Nam API đang hoạt động bình thường!",
    trangThai = "Online",
    thoiGian = DateTime.Now
}));

app.MapControllers();

// Ưu tiên phục vụ Angular từ wwwroot (khi deploy lên MonsterASP.NET / IIS / Cloud),
// nếu chưa có wwwroot thì lấy từ ../frontend-angular/dist/nha-hang-angular/browser (khi chạy local).
var wwwrootPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var localAngularDistPath = Path.GetFullPath(
    Path.Combine(app.Environment.ContentRootPath, "..", "frontend-angular", "dist", "nha-hang-angular", "browser"));

var spaPath = Directory.Exists(wwwrootPath) && File.Exists(Path.Combine(wwwrootPath, "index.html"))
    ? wwwrootPath
    : (Directory.Exists(localAngularDistPath) ? localAngularDistPath : null);

if (!string.IsNullOrEmpty(spaPath))
{
    var fileProvider = new PhysicalFileProvider(spaPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = fileProvider,
        OnPrepareResponse = ctx =>
        {
            var path = ctx.Context.Request.Path.Value ?? "";
            if (path.EndsWith("index.html", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
            }
            else if (path.StartsWith("/images/", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                     path.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Context.Response.Headers.CacheControl = "public, max-age=604800";
            }
        }
    });

    app.MapFallback(async context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(Path.Combine(spaPath, "index.html"));
    });
}
else
{
    app.MapGet("/", () => Results.Json(new
    {
        thongBao = "Backend Nhà Hàng Phương Nam API đang hoạt động bình thường!",
        trangThai = "Online",
        thoiGian = DateTime.Now
    }));
}

// Khi chạy trên IIS / MonsterASP.NET / Cloud hosting, để hệ thống tự gán cổng qua ASPNETCORE_URLS / IIS In-Process.
// Khi chạy local trực tiếp bằng dotnet run, giữ nguyên cổng 5000.
var isCloudOrIis = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_PORT")) ||
                   !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")) ||
                   !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME"));

if (isCloudOrIis)
{
    app.Run();
}
else
{
    app.Run("http://localhost:5000");
}
