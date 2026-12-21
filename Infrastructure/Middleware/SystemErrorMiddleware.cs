
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Infrastructure.Middleware
{
    /// <summary>
    /// Middleware ghi nhận các exception không được xử lý
    /// phát sinh trong HTTP request pipeline.
    /// </summary>
    public class SystemErrorMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<SystemErrorMiddleware> _logger;

        public SystemErrorMiddleware(
            RequestDelegate next,
            ILogger<SystemErrorMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (OperationCanceledException)
                when (context.RequestAborted.IsCancellationRequested)
            {
                // Client chủ động hủy request hoặc ngắt kết nối.
                // Không ghi nhận đây là lỗi kỹ thuật của hệ thống.
                throw;
            }
            catch (Exception exception)
            {
                try
                {
                    var errorLogService = context.RequestServices
                        .GetRequiredService<ISystemErrorLogService>();

                    await errorLogService.LogAsync(
                        exception,
                        context,
                        category: "HttpRequest",
                        source: "SystemErrorMiddleware");
                }
                catch (Exception loggingException)
                {
                    // Không để lỗi ghi nhật ký ảnh hưởng đến exception gốc.
                    try
                    {
                        _logger.LogError(
                            loggingException,
                            "Không thể ghi nhật ký lỗi kỹ thuật. " +
                            "Exception gốc: {OriginalError}",
                            exception.Message);
                    }
                    catch
                    {
                        // Bảo đảm không phát sinh thêm exception
                        // từ chính quá trình xử lý lỗi.
                    }
                }

                // Chuyển tiếp exception gốc cho ASP.NET Core xử lý.
                throw;
            }
        }
    }
}
