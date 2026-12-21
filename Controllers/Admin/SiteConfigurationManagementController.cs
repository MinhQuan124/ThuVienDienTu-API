using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [Route("Admin/SiteConfiguration")]
    public sealed class SiteConfigurationManagementController
        : StaffBaseController
    {
        private static readonly string[] AllowedKeys =
        {
            "Homepage",
            "Footer",
            "Theme"
        };

        private readonly AppDbContext _db;
        private readonly ILogger<SiteConfigurationManagementController> _logger;
        private readonly IActivityLogService _activityLogService;

        public SiteConfigurationManagementController(
            AppDbContext db,
            ILogger<SiteConfigurationManagementController> logger,
            IActivityLogService activityLogService)
        {
            _db = db;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        [HttpGet("{key}")]
        [Authorize(Policy = "SiteConfiguration.View")]
        public async Task<IActionResult> Get(
            string key,
            CancellationToken cancellationToken)
        {
            var normalizedKey = NormalizeKey(key);

            if (normalizedKey == null)
            {
                return BadRequest(new
                {
                    message = "Nhóm cấu hình không hợp lệ."
                });
            }

            var configuration = await _db.SiteConfigurations
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Key == normalizedKey,
                    cancellationToken);

            if (configuration == null)
            {
                return NotFound(new
                {
                    message = "Chưa có cấu hình cho nhóm này."
                });
            }

            return Content(
                configuration.ValueJson,
                "application/json; charset=utf-8");
        }

        [HttpPut("{key}")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "SiteConfiguration.Edit")]
        public async Task<IActionResult> Save(
            string key,
            [FromBody] SaveSiteConfigurationRequest request,
            CancellationToken cancellationToken)
        {
            var normalizedKey = NormalizeKey(key);

            if (normalizedKey == null)
            {
                return BadRequest(new
                {
                    message = "Nhóm cấu hình không hợp lệ."
                });
            }

            if (request == null ||
                string.IsNullOrWhiteSpace(request.Value))
            {
                return BadRequest(new
                {
                    message = "Thiếu nội dung cấu hình."
                });
            }

            if (request.Value.Length > 200_000)
            {
                return BadRequest(new
                {
                    message = "Cấu hình vượt quá giới hạn 200 KB."
                });
            }

            string json;

            try
            {
                using var document = JsonDocument.Parse(request.Value);

                if (document.RootElement.ValueKind !=
                    JsonValueKind.Object)
                {
                    return BadRequest(new
                    {
                        message = "Cấu hình phải là một JSON object."
                    });
                }

                json = document.RootElement.GetRawText();
            }
            catch (JsonException)
            {
                return BadRequest(new
                {
                    message = "JSON cấu hình không hợp lệ."
                });
            }

            var configuration = await _db.SiteConfigurations
                .SingleOrDefaultAsync(
                    x => x.Key == normalizedKey,
                    cancellationToken);

            var isCreate = configuration == null;
            var oldValueJson = configuration?.ValueJson;

            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (configuration == null)
            {
                configuration = new SiteConfiguration
                {
                    Key = normalizedKey,
                    ValueJson = json,
                    UpdatedAt = DateTime.UtcNow,
                    UpdatedBy = userId
                };

                _db.SiteConfigurations.Add(configuration);
            }
            else
            {
                configuration.ValueJson = json;
                configuration.UpdatedAt = DateTime.UtcNow;
                configuration.UpdatedBy = userId;
            }

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể lưu cấu hình website {Key}.",
                    normalizedKey);

                return Problem(
                    title: "Không thể lưu cấu hình website.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            await TryLogConfigurationActivityAsync(
                action: isCreate ? "Create" : "Update",
                key: normalizedKey,
                oldValueJson: oldValueJson,
                newValueJson: configuration.ValueJson);

            return Ok(new
            {
                message = "Đã lưu cấu hình.",
                key = configuration.Key,
                updatedAt = configuration.UpdatedAt
            });
        }

        private async Task TryLogConfigurationActivityAsync(
            string action,
            string key,
            string? oldValueJson,
            string newValueJson)
        {
            try
            {
                // Không đưa toàn bộ JSON cấu hình vào nhật ký vì nội dung có thể
                // lớn và có thể chứa thông tin không phù hợp để lưu trong audit log.
                var oldValues = oldValueJson == null
                    ? null
                    : JsonSerializer.Serialize(CreateValueSummary(oldValueJson));

                var newValues = JsonSerializer.Serialize(
                    CreateValueSummary(newValueJson));

                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                        UserName = User.Identity?.Name,
                        FullName = User.FindFirstValue("FullName"),
                        UserRole = User.FindFirstValue(ClaimTypes.Role),
                        Action = action,
                        Module = "SiteConfiguration",
                        Description = action == "Create"
                            ? $"Tạo cấu hình website nhóm {key}."
                            : $"Cập nhật cấu hình website nhóm {key}.",
                        EntityType = "SiteConfiguration",
                        EntityId = key,
                        EntityName = key,
                        OldValues = oldValues,
                        NewValues = newValues,
                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // ActivityLogs không được làm ảnh hưởng việc lưu cấu hình website.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho cấu hình website {Key}.",
                    key);
            }
        }

        private static object CreateValueSummary(string valueJson)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(valueJson));

            return new
            {
                Length = valueJson.Length,
                Sha256 = Convert.ToHexString(hash)
            };
        }

        private static string? NormalizeKey(string? key)
        {
            return AllowedKeys.FirstOrDefault(
                x => string.Equals(
                    x,
                    key,
                    StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class SaveSiteConfigurationRequest
    {
        public string Value { get; set; } = string.Empty;
    }
}
