
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;

namespace ThuVienDienTuApi.Services.Audit
{
    public sealed class ActivityLogService : IActivityLogService
    {
        private readonly AppDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<ActivityLogService> _logger;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        };

        public ActivityLogService(
            AppDbContext context,
            IHttpContextAccessor httpContextAccessor,
            ILogger<ActivityLogService> logger)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        public async Task LogAsync(
            ActivityLogRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            if (string.IsNullOrWhiteSpace(request.Action))
                throw new ArgumentException("Action không được để trống.");

            if (string.IsNullOrWhiteSpace(request.Module))
                throw new ArgumentException("Module không được để trống.");

            var httpContext = _httpContextAccessor.HttpContext;
            var user = httpContext?.User;

            // Ưu tiên thông tin được truyền trực tiếp từ request.
            // Nếu không có thì lấy từ Claims đăng nhập.
            var userId = request.UserId
                ?? user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var userName = request.UserName
                ?? user?.Identity?.Name
                ?? user?.FindFirst(ClaimTypes.Email)?.Value;

            var fullName = request.FullName
                ?? user?.FindFirst("FullName")?.Value;

            var userRole = request.UserRole
                ?? user?.FindFirst(ClaimTypes.Role)?.Value;

            var isAuthenticated =
                !string.IsNullOrWhiteSpace(userId) ||
                user?.Identity?.IsAuthenticated == true;

            var userType = GetUserType(userRole, isAuthenticated);

            var activityLog = new ActivityLog
            {
                UserId = userId,
                UserName = userName,
                FullName = fullName,
                UserRole = userRole,
                UserType = userType,

                Action = request.Action.Trim(),
                Module = request.Module.Trim(),
                Description = request.Description,

                EntityType = request.EntityType,
                EntityId = request.EntityId,
                EntityName = request.EntityName,

                OldValues = SerializeValues(request.OldValues),
                NewValues = SerializeValues(request.NewValues),

                IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
                UserAgent = httpContext?.Request.Headers.UserAgent.ToString(),
                RequestPath = httpContext?.Request.Path.Value,
                HttpMethod = httpContext?.Request.Method,

                IsSuccess = request.IsSuccess,
                ErrorMessage = request.ErrorMessage,

                CorrelationId = httpContext?.TraceIdentifier,
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                _context.ActivityLogs.Add(activityLog);

                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                // Không để lỗi ghi nhật ký làm gián đoạn nghiệp vụ chính.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog. Action: {Action}, Module: {Module}",
                    request.Action,
                    request.Module);
            }
        }

        private static string? SerializeValues(object? values)
        {
            if (values == null)
                return null;

            try
            {
                return JsonSerializer.Serialize(values, JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        private static string? GetUserType(string? role, bool isAuthenticated)
        {
            if (!isAuthenticated)
                return "Anonymous";

            return role?.Trim().ToLowerInvariant() switch
            {
                "admin" => "Admin",
                "staff" => "Staff",
                _ => "Reader"
            };
        }
    }
}
