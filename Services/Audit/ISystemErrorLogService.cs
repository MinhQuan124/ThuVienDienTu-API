
using Microsoft.AspNetCore.Http;

namespace ThuVienDienTuApi.Services.Audit
{
    public interface ISystemErrorLogService
    {
        Task LogAsync(
            Exception exception,
            HttpContext? httpContext = null,
            string category = "Application",
            string? source = null);
    }
}
