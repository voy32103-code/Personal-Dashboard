using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using MyPortfolio.Web.Hubs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.HttpOverrides;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using FluentValidation;
using FluentValidation.AspNetCore;
using System.Threading.RateLimiting;
using MyPortfolio.Web.Infrastructure;
using CloudinaryDotNet;
using MyPortfolio.Core.Interfaces;
using MyPortfolio.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. KHU VỰC ĐĂNG KÝ DỊCH VỤ (Services)
// 
// ==========================================

// 1.1. Đăng ký Database
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"),
        b => b.MigrationsAssembly("MyPortfolio.Infrastructure")));

// 1.2. Đăng ký Identity (Quản lý User)
builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    // Password Policy — đủ mạnh cho production
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequiredLength = 8;
    // Lockout — khóa tài khoản sau 5 lần nhập sai
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddUserValidator<OwnerEmailValidator>();

// 1.3. Cấu hình Cookie & Upload
builder.Services.ConfigureApplicationCookie(options => {
    options.LoginPath = "/Login";
});

builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 100 * 1024 * 1024; // 100MB
});

// 1.4. Đăng ký SignalR, Razor Pages, Web API & Swagger
builder.Services.AddSignalR();
builder.Services.AddSingleton<ListeningRooms>();
builder.Services.AddRazorPages();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// 1.5. Đăng ký FluentValidation
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddFluentValidationClientsideAdapters();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddScoped<IContactNotifier, SmtpContactNotifier>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("contact", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(5) }));
});

// 1.6. Đăng ký Application Services
// Đăng ký Cloudinary
try
{
    var cloudinaryUrl = builder.Configuration["CLOUDINARY_URL"] ?? Environment.GetEnvironmentVariable("CLOUDINARY_URL");
    if (!string.IsNullOrEmpty(cloudinaryUrl) && cloudinaryUrl.StartsWith("cloudinary://", StringComparison.OrdinalIgnoreCase))
    {
        builder.Services.AddSingleton<ICloudinary>(new Cloudinary(cloudinaryUrl));
    }
    else
    {
        var configSection = builder.Configuration.GetSection("Cloudinary");
        var cloudName = configSection["CloudName"] ?? "dev_cloud";
        var apiKey = configSection["ApiKey"] ?? "dev_key";
        var apiSecret = configSection["ApiSecret"] ?? "dev_secret";

        var account = new Account(cloudName, apiKey, apiSecret);
        builder.Services.AddSingleton<ICloudinary>(new Cloudinary(account));
    }
}
catch
{
    var fallbackAccount = new Account("dev_cloud", "dev_key", "dev_secret");
    builder.Services.AddSingleton<ICloudinary>(new Cloudinary(fallbackAccount));
}

// H-3: IFileUploadService — tập trung logic upload, validate, xóa file, tránh copy-paste
builder.Services.AddScoped<IFileUploadService, FileUploadService>();

// Đăng ký dịch vụ lời bài hát tự động (LRCLIB Integration)
builder.Services.AddHttpClient<ILyricsService, LrcLibLyricsService>(client =>
{
    client.BaseAddress = new Uri("https://lrclib.net/api/");
    client.Timeout = TimeSpan.FromSeconds(10);
});

// 1.7. Đăng ký Google Authentication
builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
        IConfigurationSection googleAuthNSection = builder.Configuration.GetSection("Authentication:Google");
        options.ClientId = googleAuthNSection["ClientId"] ?? string.Empty;
        options.ClientSecret = googleAuthNSection["ClientSecret"] ?? string.Empty;

        //  THÊM ĐOẠN NÀY ĐỂ ÉP GOOGLE LUÔN HỎI LẠI TÀI KHOẢN 
        options.Events.OnRedirectToAuthorizationEndpoint = context =>
        {
            // Thêm tham số prompt=select_account vào URL gửi đi Google
            context.Response.Redirect(context.RedirectUri + "&prompt=select_account");
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("OwnerOnly", policy =>
        policy.RequireAuthenticatedUser()
              .RequireClaim(System.Security.Claims.ClaimTypes.Email,
                  OwnerEmailValidator.OwnerEmail(builder.Configuration)));
});


// 1.6. CẤU HÌNH REDIS (Phải nằm ở đây, TRƯỚC khi Build) 
var redisConnection = builder.Configuration.GetConnectionString("RedisConnection")
                      ?? Environment.GetEnvironmentVariable("RedisConnection");

if (!string.IsNullOrEmpty(redisConnection))
{
    var redisConfig = StackExchange.Redis.ConfigurationOptions.Parse(redisConnection);
    if (!redisConnection.Contains("syncTimeout", StringComparison.OrdinalIgnoreCase))
    {
        redisConfig.SyncTimeout = 500;
    }
    if (!redisConnection.Contains("connectTimeout", StringComparison.OrdinalIgnoreCase))
    {
        redisConfig.ConnectTimeout = 1000;
    }
    if (!redisConnection.Contains("abortConnect", StringComparison.OrdinalIgnoreCase))
    {
        redisConfig.AbortOnConnectFail = false;
    }

    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.ConfigurationOptions = redisConfig;
        options.InstanceName = "MyPortfolio_"; // Tiền tố để không bị trùng key
    });
}
else
{
    // Nếu chưa có Redis thì chạy tạm bộ nhớ trong (để không bị lỗi khi dev)
    builder.Services.AddDistributedMemoryCache();
}
// --- THÊM ĐOẠN NÀY ĐỂ XỬ LÝ PROXY CỦA RENDER ---
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Xóa các proxy mặc định để cho phép Render load balancer truyền header vào
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
    options.ForwardLimit = 1; // Chỉ tin tưởng 1 hop từ Render Load Balancer
});
builder.Services.AddResponseCaching();
builder.Services.AddAntiforgery(options => {
    options.Cookie.Name = "XSRF-TOKEN";
    options.HeaderName = "RequestVerificationToken";
});
// -----------------------------------------------

// 1.7. CẤU HÌNH OPENTELEMETRY (Metrics & Tracing)
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService("MyPortfolio.Web"))
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation();
        tracing.AddHttpClientInstrumentation();
    })
    .WithMetrics(metrics =>
    {
        metrics.AddAspNetCoreInstrumentation();
        metrics.AddHttpClientInstrumentation();
        metrics.AddRuntimeInstrumentation();
        metrics.AddPrometheusExporter(); // Khôi phục dòng này
    });

// ==========================================
// 2. BUILD ỨNG DỤNG (Chốt sổ Services)
// ==========================================
var app = builder.Build();

// ==========================================
// 3. KHU VỰC PIPELINE (Middleware)
// ==========================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}
app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Static files có fingerprint (?v=... từ asp-append-version): cache dài 1 năm, immutable
        if (ctx.Context.Request.Query.ContainsKey("v"))
        {
            ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else
        {
            // Static files không có fingerprint: max-age ngắn (600s = 10 phút) tránh stale cache
            ctx.Context.Response.Headers.CacheControl = "public, max-age=600";
        }
    }
});
app.UseStatusCodePagesWithReExecute("/Status", "?code={0}");
app.UseRouting();
app.UseRateLimiter();
// Gỡ bỏ UseResponseCaching: Không có tác dụng vì Razor Pages luôn kèm Set-Cookie (XSRF-TOKEN) khiến middleware từ chối cache.
// Kiểm tra Production (my-portfolio-web-ex66.onrender.com): Reverse proxy (Cloudflare) đã nén tự động với Content-Encoding: br (Brotli).
// Không bật ResponseCompression trong Kestrel để tránh lãng phí CPU nén 2 lần và bảo vệ chống tấn công BREACH (lộ token qua HTTPS).

// Cấu hình Swagger UI ở môi trường Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Map Prometheus scraping endpoint
app.MapPrometheusScrapingEndpoint();

// Xác thực & Phân quyền phải nằm sau Routing
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapControllers(); // Map các Controller của Web API
app.MapHub<MusicHub>("/musicHub");

// Tự động Migrate Database + Seed Profile User
// C-3: Seed logic tập trung ở đây — KHÔNG seed trong OnGetAsync của Profile page
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var context = services.GetRequiredService<MyPortfolio.Infrastructure.Data.ApplicationDbContext>();
        context.Database.Migrate();

        // Seed profile user nếu chưa tồn tại (chạy 1 lần duy nhất)
        if (!context.Users.Any())
        {
            var config = services.GetRequiredService<IConfiguration>();
            context.Users.Add(new MyPortfolio.Core.Entities.User
            {
                Name = config["Profile:Name"] ?? "VÕ HƯNG YÊN",
                Email = config["Profile:Email"] ?? string.Empty,
                Phone = config["Profile:Phone"] ?? string.Empty,
                Summary = config["Profile:Summary"] ?? "SE Student @ HUFLIT • .NET Full-Stack Developer",
                AvatarPath = config["Profile:AvatarPath"] ?? "/images/no-image.png",
            });
            await context.SaveChangesAsync();
            logger.LogInformation("Seeded default profile user.");
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Lỗi khi khởi tạo Database.");
    }
}

app.Run();