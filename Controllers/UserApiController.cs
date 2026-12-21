using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace ThuVienDienTuApi.ApiControllers
{
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Route("api/user")]
    [ApiController]
    public class UserApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<UserApiController> _logger;

        public UserApiController(
            AppDbContext context,
            IWebHostEnvironment env,
            IActivityLogService activityLogService,
            ILogger<UserApiController> logger)
        {
            _context = context;
            _env = env;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // ======================================================
        // 🔹 LẤY PROFILE ĐẦY ĐỦ
        // ======================================================
        [HttpGet("me")]
        public async Task<IActionResult> GetProfile()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            var user = await _context.Users
                .Include(u => u.Wallet)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                user.Id,
                user.FullName,
                user.PhoneNumber,
                user.Email,
                user.Gender,
                user.DateOfBirth,
                user.Organization,
                user.ReaderType,
                user.Role,
                user.Status,
                avatar = user.Avatar != null ? baseUrl + user.Avatar : null,
                coins = user.Wallet?.Balance ?? 0
            });
        }

        // ======================================================
        // 🔹 CẬP NHẬT PROFILE
        // ======================================================
        [HttpPut("update")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            var oldValues = new
            {
                user.FullName,
                user.Gender,
                user.Organization,
                user.ReaderType,
                user.DateOfBirth
            };

            user.FullName = dto.FullName ?? user.FullName;
            user.Gender = dto.Gender ?? user.Gender;
            user.Organization = dto.Organization ?? user.Organization;
            user.ReaderType = dto.ReaderType ?? user.ReaderType;
            user.DateOfBirth = dto.DateOfBirth ?? user.DateOfBirth;
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            var newValues = new
            {
                user.FullName,
                user.Gender,
                user.Organization,
                user.ReaderType,
                user.DateOfBirth
            };

            await TryLogActivityAsync(
                action: "UpdateProfile",
                description: "Người dùng cập nhật thông tin hồ sơ cá nhân.",
                entityId: user.Id,
                entityName: user.FullName,
                oldValues: oldValues,
                newValues: newValues);

            return Ok(new { message = "Cập nhật thành công" });
        }

        // ======================================================
        // 🔹 UPLOAD AVATAR
        // ======================================================
        [HttpPost("avatar")]
        public async Task<IActionResult> UploadAvatar(IFormFile file)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            if (file == null || file.Length == 0)
                return BadRequest("File không hợp lệ");

            var uploadDir = Path.Combine(_env.WebRootPath, "uploads/avatars");
            Directory.CreateDirectory(uploadDir);

            var fileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
            var filePath = Path.Combine(uploadDir, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var user = await _context.Users.FindAsync(userId);
            var oldAvatar = user.Avatar;
            user.Avatar = $"/uploads/avatars/{fileName}";
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "UpdateAvatar",
                description: "Người dùng cập nhật ảnh đại diện.",
                entityId: user.Id,
                entityName: user.FullName,
                oldValues: new { Avatar = oldAvatar },
                newValues: new { Avatar = user.Avatar });

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                avatar = baseUrl + user.Avatar
            });
        }

        // ======================================================
        // 🔹 ĐỔI MẬT KHẨU
        // ======================================================
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return NotFound();

            // kiểm tra mật khẩu cũ
            if (!BCrypt.Net.BCrypt.Verify(dto.OldPassword, user.PasswordHash))
                return BadRequest(new { message = "Mật khẩu cũ không đúng" });

            var hadPassword = user.HasPassword;
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
            user.HasPassword = true;
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "ChangePassword",
                description: "Người dùng đổi mật khẩu thành công.",
                entityId: user.Id,
                entityName: user.FullName,
                oldValues: new { HasPassword = hadPassword },
                newValues: new { HasPassword = user.HasPassword });

            return Ok(new { message = "Đổi mật khẩu thành công" });
        }

        // ======================================================
        // ACTIVITY LOG - KHÔNG ĐỂ LỖI GHI LOG ẢNH HƯỞNG NGHIỆP VỤ
        // ======================================================
        private async Task TryLogActivityAsync(
            string action,
            string description,
            string? entityId = null,
            string? entityName = null,
            object? oldValues = null,
            object? newValues = null)
        {
            try
            {
                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                        UserName = User.Identity?.Name,
                        FullName = User.FindFirstValue("FullName"),
                        UserRole = User.FindFirstValue(ClaimTypes.Role),
                        Action = action,
                        Module = "User",
                        Description = description,
                        EntityType = "User",
                        EntityId = entityId,
                        EntityName = entityName,
                        OldValues = oldValues == null
                            ? null
                            : JsonSerializer.Serialize(oldValues),
                        NewValues = newValues == null
                            ? null
                            : JsonSerializer.Serialize(newValues),
                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho User. Action={Action}, EntityId={EntityId}",
                    action,
                    entityId);
            }
        }
    }

    // ======================================================
    // DTOs
    // ======================================================

    public class UpdateProfileDto
    {
        public string? FullName { get; set; }
        public string? Gender { get; set; }
        public string? Organization { get; set; }
        public string? ReaderType { get; set; }
        public DateTime? DateOfBirth { get; set; }
    }

    public class ChangePasswordDto
    {
        public string OldPassword { get; set; }
        public string NewPassword { get; set; }
    }
}
