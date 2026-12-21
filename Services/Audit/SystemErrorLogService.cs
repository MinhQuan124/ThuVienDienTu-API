
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;
using System.Security.Claims;

namespace ThuVienDienTuApi.Services.Audit
{
    public class SystemErrorLogService : ISystemErrorLogService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<SystemErrorLogService> _logger;

        // Giới hạn kích thước StackTrace để tránh lưu dữ liệu bất thường quá lớn.
        private const int MaxStackTraceLength = 50000;

        public SystemErrorLogService(
            IServiceScopeFactory scopeFactory,
            ILogger<SystemErrorLogService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task LogAsync(
            Exception exception,
            HttpContext? httpContext = null,
            string category = "Application",
            string? source = null)
        {
            if (exception is null)
                return;

            try
            {
                var user = httpContext?.User;

                var log = new SystemErrorLog
                {
                    OccurredAt = DateTime.UtcNow,

                    Level = "Error",

                    Category = Truncate(category, 100)
                        ?? "Application",

                    Source = Truncate(
                        source ?? exception.TargetSite?.DeclaringType?.FullName,
                        200),

                    Message = Truncate(
                        exception.Message,
                        2000) ?? "Unknown error",

                    ExceptionType = Truncate(
                        exception.GetType().FullName,
                        300),

                    StackTrace = Truncate(
                        exception.ToString(),
                        MaxStackTraceLength),

                    RequestPath = Truncate(
                        httpContext?.Request.Path.Value,
                        500),

                    HttpMethod = Truncate(
                        httpContext?.Request.Method,
                        20),

                    UserId = Truncate(
                        user?.FindFirstValue(ClaimTypes.NameIdentifier),
                        450),

                    UserName = Truncate(
                        user?.Identity?.Name,
                        150),

                    IpAddress = Truncate(
                        httpContext?.Connection.RemoteIpAddress?.ToString(),
                        100),

                    CorrelationId = Truncate(
                        httpContext?.TraceIdentifier,
                        100),

                    IsResolved = false
                };

                // Tạo scope riêng để sử dụng DbContext độc lập
                // với DbContext của request đang gặp lỗi.
                await using var scope = _scopeFactory.CreateAsyncScope();

                var dbContext = scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                dbContext.SystemErrorLogs.Add(log);

                // Không phụ thuộc vào trạng thái hủy request của client.
                await dbContext.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception loggingException)
            {
                // Không để lỗi ghi nhật ký che mất exception ban đầu.
                try
                {
                    _logger.LogError(
                        loggingException,
                        "Không thể lưu SystemErrorLog. " +
                        "Lỗi gốc: {OriginalError}",
                        exception.Message);
                }
                catch
                {
                    // Không phát sinh thêm lỗi từ chính quá trình ghi log.
                }
            }
        }

        private static string? Truncate(
            string? value,
            int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            value = value.Trim();

            return value.Length <= maxLength
                ? value
                : value[..maxLength];
        }
    }
}
