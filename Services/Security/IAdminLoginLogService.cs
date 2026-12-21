using ThuVienDienTuApi.Models.UserSecurity;

namespace ThuVienDienTuApi.Services.Security;

public interface IAdminLoginLogService
{
    Task LogSuccessAsync(
        string? email,
        string? ipAddress,
        string? userAgent);

    Task LogFailedAsync(
        string? email,
        string? ipAddress,
        string? userAgent,
        string message);

    Task LogLockedAsync(
        string? email,
        string? ipAddress,
        string? userAgent);
}