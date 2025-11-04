using ThuVienDienTuApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

// ====== JWT CONFIG ======
var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.UTF8.GetBytes(jwtSettings["Key"]);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(key)
    };
});

// ====== DATABASE ======
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ====== MVC + Swagger ======
builder.Services.AddControllersWithViews()
    .AddJsonOptions(options =>
    {
        // Giữ nguyên tên property trong C# (PascalCase),
        // không tự động đổi thành camelCase trong JSON
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();


// ====== SESSION ======
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// ====== CORS ======
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// ====== UPLOAD FILE LIMIT ======
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = long.MaxValue; // Không giới hạn upload
    options.ValueLengthLimit = int.MaxValue;
    options.MemoryBufferThreshold = int.MaxValue;
});


// ====== Kestrel limit (áp dụng khi deploy hoặc chạy trực tiếp) ======
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    // Bỏ giới hạn kích thước request
    serverOptions.Limits.MaxRequestBodySize = null;

    // Nếu muốn có giới hạn cụ thể, để tầm 200MB:
    // serverOptions.Limits.MaxRequestBodySize = 200 * 1024 * 1024;

    serverOptions.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(10);
    serverOptions.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(10);
});

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddAuthorization();
builder.Services.AddHttpClient();

var app = builder.Build();

// ====== AUTO MIGRATION + ADMIN SEED ======
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    if (!db.Users.Any(u => u.Email == "admin@thuvienvinhphuc.com"))
    {
        var admin = new ThuVienDienTuApi.Models.User
        {
            FullName = "admin",
            Email = "admin@thuvienvinhphuc.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("@thuvienvinhphuc"),
            Role = "Admin"
        };
        db.Users.Add(admin);
        db.SaveChanges();
        Console.WriteLine("✅ Đã tạo tài khoản admin mặc định!");
    }
}

// ====== MIDDLEWARE ======
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseCors("AllowFrontend");
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

// ====== ADMIN LOGIN CHECK ======
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value?.ToLower();

    if (path.Contains("/api/") || path.Contains("/auth/") || path.Contains("/swagger") || path.Contains("/admin/login"))

    {
        await next();
        return;
    }

    if (string.IsNullOrEmpty(context.Session.GetString("Email")) &&
        context.Request.Cookies.ContainsKey("Email"))
    {
        context.Session.SetString("Email", context.Request.Cookies["Email"]);
        context.Session.SetString("Fullname", context.Request.Cookies["Fullname"]);
        context.Session.SetString("Role", context.Request.Cookies["Role"]);
    }

    if (string.IsNullOrEmpty(context.Session.GetString("Email")))
    {
        context.Response.Redirect("/Admin/Login");
        return;
    }

    await next();
});

// ====== ROUTING ======
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Books}/{action=Index}/{id?}");

// ====== SWAGGER ======
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        Console.WriteLine("🔥 Lỗi: " + ex.Message);
        throw;
    }
});

app.Run();


Console.WriteLine(BCrypt.Net.BCrypt.HashPassword("123456"));

