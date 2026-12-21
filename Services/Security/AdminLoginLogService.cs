using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.UserSecurity;

namespace ThuVienDienTuApi.Services.Security;

public class AdminLoginLogService : IAdminLoginLogService
{
    private readonly AppDbContext _context;
    private readonly ILogger<AdminLoginLogService> _logger;

    public AdminLoginLogService(
        AppDbContext context,
        ILogger<AdminLoginLogService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task LogSuccessAsync(
        string? email,
        string? ipAddress,
        string? userAgent)
    {
        await SaveAsync(new AdminLoginLog
        {
            Email = email,
            Result = "Success",
            Message = "Đăng nhập thành công",
            IpAddress = ipAddress,
            UserAgent = userAgent,
            LoginTime = DateTime.UtcNow
        });
    }

    public async Task LogFailedAsync(
        string? email,
        string? ipAddress,
        string? userAgent,
        string message)
    {
        await SaveAsync(new AdminLoginLog
        {
            Email = email,
            Result = "Failed",
            Message = message,
            IpAddress = ipAddress,
            UserAgent = userAgent,
            LoginTime = DateTime.UtcNow
        });
    }

    public async Task LogLockedAsync(
        string? email,
        string? ipAddress,
        string? userAgent)
    {
        await SaveAsync(new AdminLoginLog
        {
            Email = email,
            Result = "Locked",
            Message = "Tài khoản tạm thời bị khóa do đăng nhập sai nhiều lần",
            IpAddress = ipAddress,
            UserAgent = userAgent,
            LoginTime = DateTime.UtcNow
        });
    }

    private async Task SaveAsync(AdminLoginLog log)
    {
        try
        {
            _context.AdminLoginLogs.Add(log);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Không thể ghi AdminLoginLog cho tài khoản {Email}",
                log.Email);

            // Không throw để việc ghi log không làm hỏng quá trình đăng nhập.
        }
    }
}