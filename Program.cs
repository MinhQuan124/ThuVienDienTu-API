
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Net;
using System.Security.Authentication;
using System.Security.Claims;
using System.Text;
using ThuVienDienTuApi.Authorization;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Data.Seeders;
using ThuVienDienTuApi.Hubs;
using ThuVienDienTuApi.Infrastructure.Middleware;
using ThuVienDienTuApi.Infrastructure.SignalR;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Services.Books;
using ThuVienDienTuApi.Services.Books.Marc21;
using ThuVienDienTuApi.Services.Books.Search;
using ThuVienDienTuApi.Services.HostedServices;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Services.News;
using ThuVienDienTuApi.Services.PaymentProviders;
using ThuVienDienTuApi.Services.Security;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Services.Statistics;

#region FORCE IPV4 + TLS

AppContext.SetSwitch("System.Net.DisableIPv6", true);

ServicePointManager.Expect100Continue = false;
ServicePointManager.DefaultConnectionLimit = 100;
ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
ServicePointManager.UseNagleAlgorithm = false;

#endregion

var builder = WebApplication.CreateBuilder(args);

#region DATA PROTECTION - MFA SECURITY

// Data Protection key ring phải được lưu bền vững.
// Không lưu trong wwwroot và không dùng chung key giữa DEV/PRODUCTION.

if (!OperatingSystem.IsWindows())
{
    throw new PlatformNotSupportedException(
        "Cấu hình Data Protection hiện tại yêu cầu Windows DPAPI.");
}

var keyRingPath = builder.Configuration[
    "DataProtection:KeyRingPath"];

if (string.IsNullOrWhiteSpace(keyRingPath))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Production bắt buộc cấu hình DataProtection:KeyRingPath.");
    }

    keyRingPath = Path.Combine(
        builder.Environment.ContentRootPath,
        "App_Data",
        "DataProtection-Keys");
}

keyRingPath = Path.GetFullPath(keyRingPath);

Directory.CreateDirectory(keyRingPath);

builder.Services
    .AddDataProtection()
    .SetApplicationName("ThuVienDienTuApi")
    .PersistKeysToFileSystem(
        new DirectoryInfo(keyRingPath))
    .ProtectKeysWithDpapi(
        protectToLocalMachine: true);

#endregion

#region JWT CONFIGURATION

var jwtSettings = builder.Configuration.GetSection("Jwt");

var jwtKey = jwtSettings["Key"];
var jwtIssuer = jwtSettings["Issuer"];
var jwtAudience = jwtSettings["Audience"];

if (string.IsNullOrWhiteSpace(jwtKey) ||
    Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "Cấu hình Jwt:Key không hợp lệ. Khóa JWT phải có ít nhất 32 byte.");
}

if (string.IsNullOrWhiteSpace(jwtIssuer) ||
    string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException(
        "Thiếu cấu hình Jwt:Issuer hoặc Jwt:Audience.");
}

var key = Encoding.UTF8.GetBytes(jwtKey);

#endregion


#region AUTHENTICATION: COOKIE + JWT

const string MfaPendingCookie = "MfaPendingCookie";

builder.Services
    .AddAuthentication(options =>
    {
        // Giữ nguyên JWT làm scheme mặc định cho API.
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme =
            JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme =
            JwtBearerDefaults.AuthenticationScheme;
    })

.AddCookie(
    CookieAuthenticationDefaults.AuthenticationScheme,
    options =>
    {
        // Cookie đăng nhập quản trị chính thức.
        options.Cookie.Name = "__Host-ThuVien-Admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.Path = "/";

        options.LoginPath = "/Admin/Login";
        options.AccessDeniedPath = "/Admin/AccessDenied";

        // Thời hạn mặc định của vé xác thực.
        // Thời hạn thực tế được thiết lập tại SignInAsync.
        options.ExpireTimeSpan = TimeSpan.FromHours(8);

        // Cho phép gia hạn phiên khi người dùng còn hoạt động.
        options.SlidingExpiration = true;

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.Redirect("/Admin/Login");
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.Redirect("/Admin/AccessDenied");
            return Task.CompletedTask;
        };
    })

    .AddCookie(
        MfaPendingCookie,
        options =>
        {
            // Cookie chỉ dùng trong bước xác minh OTP.
            options.Cookie.Name = "__Host-ThuVien-MfaPending";

            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
            options.Cookie.SameSite = SameSiteMode.Strict;

            // DEV có thể chạy HTTP; production bắt buộc HTTPS.
            options.Cookie.SecurePolicy =
                builder.Environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;

            options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            options.SlidingExpiration = false;

            options.LoginPath = "/Admin/Login";

            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.Redirect("/Admin/Login");
                return Task.CompletedTask;
            };

            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.Redirect("/Admin/AccessDenied");
                return Task.CompletedTask;
            };
        })
    .AddJwtBearer(
        JwtBearerDefaults.AuthenticationScheme,
        options =>
        {
            options.TokenValidationParameters =
                new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,

                    ValidIssuer = jwtIssuer,
                    ValidAudience = jwtAudience,
                    IssuerSigningKey =
                        new SymmetricSecurityKey(key),

                    NameClaimType = ClaimTypes.NameIdentifier,
                    RoleClaimType = ClaimTypes.Role,

                    ClockSkew = TimeSpan.FromMinutes(1)
                };

            options.Events = new JwtBearerEvents
            {
                // Cho SignalR đọc token từ query trên đúng endpoint Chat.
                OnMessageReceived = context =>
                {
                    var accessToken =
                        context.Request.Query["access_token"];

                    var path = context.HttpContext.Request.Path;

                    if (!string.IsNullOrEmpty(accessToken) &&
                        path.StartsWithSegments("/hubs/chat"))
                    {
                        context.Token = accessToken;
                    }

                    return Task.CompletedTask;
                },

                OnChallenge = context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode =
                        StatusCodes.Status401Unauthorized;

                    return Task.CompletedTask;
                }
            };
        });

#endregion


#region DATABASE

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Chưa cấu hình ConnectionStrings:DefaultConnection.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

#endregion

#region MVC + SWAGGER

builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;

        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

#endregion

#region CORS

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("DynamicCors", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

#endregion

#region FILE UPLOAD

// Giữ nguyên giới hạn hiện tại để không tự ý làm ảnh hưởng
// chức năng tải lên tài liệu PDF/Word đang hoạt động.
// Cần cấu hình giới hạn phù hợp trước khi triển khai production.

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = long.MaxValue;
    options.ValueLengthLimit = int.MaxValue;
    options.MemoryBufferThreshold = int.MaxValue;
});

#endregion

#region KESTREL

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = null;
    options.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(10);
    options.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(10);
});

#endregion

#region LOGGING

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

#endregion

#region SERVICES

builder.Services.AddHostedService<BookNoteCleanupService>();

builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IExpireService, ExpireService>();

// NEWS
builder.Services.AddScoped<INewsService, NewsService>();

builder.Services.AddMemoryCache();

// CAPTCHA đăng nhập quản trị
builder.Services.AddSingleton<CaptchaService>();

builder.Services.AddSingleton<ILoginAttemptService, LoginAttemptService>();
builder.Services.AddScoped<IAdminLoginLogService, AdminLoginLogService>();

builder.Services.AddScoped<IBookSearchService, BookSearchService>();
builder.Services.AddScoped<IMarc21Service, Marc21Service>();
builder.Services.AddScoped<IBookImportService, BookImportService>();

builder.Services.AddHostedService<ExpireHostedService>();

builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, CustomUserIdProvider>();

builder.Services.AddScoped<IMembershipService, MembershipService>();
builder.Services.AddScoped<IBorrowService, BorrowService>();
builder.Services.AddScoped<IBookService, BookService>();


builder.Services.AddScoped<
    IMfaRecoveryCodeService,
    MfaRecoveryCodeService>();


builder.Services.AddScoped<WalletService>();
builder.Services.AddScoped<PaymentService>();

builder.Services.AddHttpClient<ISePayProvider, SePayProvider>();

builder.Services.AddHostedService<PaymentHostedService>();

builder.Services.AddScoped<
    IContentModerationService,
    ContentModerationService>();

// Handler kiểm tra quyền thực tế trong database.
builder.Services.AddScoped<
    IAuthorizationHandler,
    PermissionAuthorizationHandler>();

builder.Services.AddScoped<TotpService>();

// Policy provider động.
builder.Services.AddSingleton<
    IAuthorizationPolicyProvider,
    PermissionPolicyProvider>();

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<
    IActivityLogService,
    ActivityLogService>();


builder.Services.AddScoped<
    ISystemErrorLogService,
    SystemErrorLogService>();


builder.Services.AddSingleton<
    VisitorTrackingService>();


#endregion

#region AUTHORIZATION POLICIES

builder.Services.AddAuthorization(options =>
{
    // API xác thực bằng JWT.
    options.AddPolicy("ApiPolicy", policy =>
    {
        policy.AddAuthenticationSchemes(
            JwtBearerDefaults.AuthenticationScheme);

        policy.RequireAuthenticatedUser();
    });

    // Khu vực quản trị dùng Cookie.
    options.AddPolicy("AdminPolicy", policy =>
    {
        policy.AddAuthenticationSchemes(
            CookieAuthenticationDefaults.AuthenticationScheme);

        policy.RequireAuthenticatedUser();
        policy.RequireRole("Admin", "Staff");
    });

    // Các policy dạng Permission:* được tạo động
    // bởi PermissionPolicyProvider.
});

#endregion

#region HTTP CLIENT: GOOGLE

builder.Services.AddHttpClient("GoogleOAuth")
    .ConfigurePrimaryHttpMessageHandler(() =>
        new HttpClientHandler
        {
            UseProxy = false,
            SslProtocols = SslProtocols.Tls12
        });

#endregion

var app = builder.Build();

#region AUTO SEED PERMISSIONS

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    // Chỉ đồng bộ danh mục quyền RBAC.
    // Không tự động tạo Admin bằng mật khẩu mặc định.
    await PermissionSeeder.SeedAsync(db);
}

#endregion


#region MIDDLEWARE

// Xử lý tập trung các exception không được xử lý.
// Không trả thông tin exception hoặc StackTrace ra bên ngoài.
app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        context.Response.StatusCode =
            StatusCodes.Status500InternalServerError;

        var acceptsJson =
            context.Request.Path.StartsWithSegments("/api") ||
            context.Request.Headers.Accept.Any(
                x => x?.Contains(
                    "application/json",
                    StringComparison.OrdinalIgnoreCase) == true);

        if (acceptsJson)
        {
            context.Response.ContentType = "application/json; charset=utf-8";

            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "Đã xảy ra lỗi trong quá trình xử lý yêu cầu."
            });
        }
        else
        {
            context.Response.ContentType = "text/plain; charset=utf-8";

            await context.Response.WriteAsync(
                "Đã xảy ra lỗi trong quá trình xử lý yêu cầu. Vui lòng thử lại sau.");
        }
    });
});

// Đặt bên trong ExceptionHandler để ghi log trước khi exception
// được ExceptionHandler xử lý.
app.UseMiddleware<SystemErrorMiddleware>();

app.UseStaticFiles();

app.UseRouting();

app.UseCors("DynamicCors");

app.UseAuthentication();

app.UseMiddleware<MembershipMiddleware>();

app.UseAuthorization();

#endregion


#region ROUTING

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");

app.MapHub<ChatHub>("/hubs/chat");

#endregion

#region SWAGGER

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

#endregion

app.Run();
