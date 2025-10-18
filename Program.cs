using ThuVienDienTuApi.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

//  JWT CONFIG
var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.UTF8.GetBytes(jwtSettings["Key"]);

// Cấu hình JWT Authentication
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

//  DATABASE
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// MVC + Swagger
builder.Services.AddControllersWithViews();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

//  SESSION 
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

//  CORS 
// Cho phép frontend (Next.js hoặc domain khác) truy cập API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy
            .WithOrigins("http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod(); // Không cần AllowCredentials vì bạn dùng JWT
    });
});


builder.Services.AddAuthorization();
builder.Services.AddHttpClient();

//  BUILD APP 
var app = builder.Build();

//  AUTO MIGRATION + ADMIN SEED 
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    // Nếu chưa có admin thì tạo mặc định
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

//  MIDDLEWARE PIPELINE 
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseCors("AllowFrontend"); // CORS phải nằm trước Auth
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

//ADMIN LOGIN CHECK 
// Middleware riêng cho khu vực Admin MVC
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value?.ToLower();

    // Bỏ qua API, Swagger, và trang Login
    if (path.Contains("/api/") || path.Contains("/swagger") || path.Contains("/admin/login"))
    {
        await next();
        return;
    }

    // Nếu có cookie mà chưa có session → khôi phục session
    if (string.IsNullOrEmpty(context.Session.GetString("UserEmail")) &&
        context.Request.Cookies.ContainsKey("UserEmail"))
    {
        context.Session.SetString("UserEmail", context.Request.Cookies["UserEmail"]);
        context.Session.SetString("UserName", context.Request.Cookies["UserName"]);
        context.Session.SetString("UserRole", context.Request.Cookies["UserRole"]);
    }

    // Nếu chưa đăng nhập mà truy cập trang /Admin
    if (path.StartsWith("/admin") &&
        string.IsNullOrEmpty(context.Session.GetString("UserEmail")))
    {
        context.Response.Redirect("/Admin/Login");
        return;
    }

    await next();
});

//  ROUTING 
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Books}/{action=Index}/{id?}");

// SWAGGER DEV 
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

//  RUN 
app.Run();
Console.WriteLine(BCrypt.Net.BCrypt.HashPassword("123456"));
