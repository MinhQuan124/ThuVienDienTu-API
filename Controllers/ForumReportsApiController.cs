using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Forum;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.ApiControllers
{
    [ApiController]
    [Route("api/forum-reports")]
    public class ForumReportsApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ForumReportsApiController> _logger;
        private readonly IActivityLogService _activityLogService;

        public ForumReportsApiController(
            AppDbContext context,
            ILogger<ForumReportsApiController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // CREATE FORUM REPORT
        // POST: /api/forum-reports
        // =========================================================
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> CreateReport(
            [FromBody] CreateForumReportRequest request,
            CancellationToken cancellationToken = default)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    message = "Bạn cần đăng nhập để báo cáo bài viết."
                });
            }

            if (request == null)
            {
                return BadRequest(new
                {
                    message = "Dữ liệu báo cáo không hợp lệ."
                });
            }

            if (string.IsNullOrWhiteSpace(request.TargetId))
            {
                return BadRequest(new
                {
                    message = "Thiếu mã bài viết cần báo cáo."
                });
            }

            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                return BadRequest(new
                {
                    message = "Lý do báo cáo không được để trống."
                });
            }

            var allowedReasons = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase)
            {
                "spam",
                "abuse",
                "advertising",
                "misinformation",
                "other"
            };

            var reason = request.Reason.Trim();

            if (!allowedReasons.Contains(reason))
            {
                return BadRequest(new
                {
                    message = "Lý do báo cáo không hợp lệ."
                });
            }

            var post = await _context.ForumPosts
                .FirstOrDefaultAsync(
                    x => x.Id == request.TargetId,
                    cancellationToken);

            if (post == null)
            {
                return NotFound(new
                {
                    message = "Bài viết diễn đàn không tồn tại."
                });
            }

            if (post.IsDeleted)
            {
                return BadRequest(new
                {
                    message = "Bài viết này không còn tồn tại."
                });
            }

            if (post.UserId == userId)
            {
                return BadRequest(new
                {
                    message =
                        "Bạn không thể báo cáo bài viết của chính mình."
                });
            }

            var alreadyReported = await _context.ForumReports
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.PostId == request.TargetId &&
                        x.ReporterUserId == userId,
                    cancellationToken);

            if (alreadyReported)
            {
                return BadRequest(new
                {
                    message =
                        "Bạn đã báo cáo bài viết này trước đó."
                });
            }

            var report = new ForumReport
            {
                Id = Guid.NewGuid().ToString(),
                PostId = post.Id,
                ReporterUserId = userId,
                Reason = reason,
                Description =
                    string.IsNullOrWhiteSpace(request.Description)
                        ? null
                        : request.Description.Trim(),
                Status = ForumReportStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.ForumReports.Add(report);

            post.ReportCount++;
            post.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            await TryLogActivityAsync(
                action: "Create",
                description: "Người dùng gửi báo cáo bài viết diễn đàn.",
                entityId: report.Id,
                entityName: $"Báo cáo bài viết {post.Id}",
                newValues: new
                {
                    ReportId = report.Id,
                    PostId = report.PostId,
                    Reason = report.Reason,
                    Status = report.Status.ToString(),
                    ReportCount = post.ReportCount
                });

            _logger.LogInformation(
                "Forum report created. " +
                "ReportId={ReportId}, " +
                "PostId={PostId}, " +
                "ReporterUserId={ReporterUserId}",
                report.Id,
                report.PostId,
                report.ReporterUserId);

            return Ok(new
            {
                message = "Báo cáo đã được gửi.",
                reportId = report.Id
            });
        }

        // =========================================================
        // GET MY FORUM REPORTS
        // GET: /api/forum-reports/my
        // =========================================================
        [HttpGet("my")]
        [Authorize]
        public async Task<IActionResult> GetMyReports(
            CancellationToken cancellationToken = default)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var reports = await _context.ForumReports
                .AsNoTracking()
                .Where(x => x.ReporterUserId == userId)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => new
                {
                    x.Id,
                    TargetType = "forum_post",
                    TargetId = x.PostId,
                    x.Reason,
                    x.Description,
                    Status = x.Status.ToString(),
                    x.ProcessNote,
                    x.CreatedAt,
                    x.ProcessedAt
                })
                .ToListAsync(cancellationToken);

            return Ok(reports);
        }

        // =========================================================
        // ACTIVITY LOG - Không để lỗi ghi log ảnh hưởng nghiệp vụ
        // =========================================================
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
                        Module = "Forum",
                        Description = description,
                        EntityType = "ForumReport",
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
                    "Không thể ghi ActivityLog cho báo cáo diễn đàn. Action={Action}, EntityId={EntityId}",
                    action,
                    entityId);
            }
        }
    }

    // =============================================================
    // REQUEST DTO
    // =============================================================
    public class CreateForumReportRequest
    {
        public string TargetId { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
