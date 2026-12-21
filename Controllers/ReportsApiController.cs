using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.ApiControllers
{
    [ApiController]
    [Route("api/reports")]
    [Authorize]
    public class ReportsApiController : ControllerBase
    {
        private static readonly HashSet<string> AllowedTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "book_page",
                "comment",
                "review"
            };

        private static readonly Dictionary<string, HashSet<string>>
            AllowedReasons = new(StringComparer.OrdinalIgnoreCase)
            {
                ["book_page"] = new HashSet<string>(
                    new[]
                    {
                        "typo",
                        "ocr_error",
                        "missing_content",
                        "wrong_page",
                        "copyright",
                        "other"
                    },
                    StringComparer.OrdinalIgnoreCase),

                ["comment"] = new HashSet<string>(
                    new[]
                    {
                        "spam",
                        "abuse",
                        "advertising",
                        "misinformation",
                        "other"
                    },
                    StringComparer.OrdinalIgnoreCase),

                ["review"] = new HashSet<string>(
                    new[]
                    {
                        "spam",
                        "abuse",
                        "fake_review",
                        "other"
                    },
                    StringComparer.OrdinalIgnoreCase)
            };

        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<ReportsApiController> _logger;

        public ReportsApiController(
            AppDbContext context,
            IActivityLogService activityLogService,
            ILogger<ReportsApiController> logger)
        {
            _context = context;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // POST: /api/reports
        // Hỗ trợ book_page, comment, review.
        // forum_post sử dụng /api/forum-reports.
        [HttpPost]
        public async Task<IActionResult> CreateReport(
            [FromBody] CreateReportDto dto,
            CancellationToken cancellationToken = default)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    message = "Bạn cần đăng nhập để gửi báo cáo."
                });
            }

            if (dto == null)
            {
                return BadRequest(new
                {
                    message = "Dữ liệu báo cáo không hợp lệ."
                });
            }

            var targetType = dto.TargetType?.Trim().ToLowerInvariant();
            var targetId = dto.TargetId?.Trim();
            var reason = dto.Reason?.Trim().ToLowerInvariant();
            var description = dto.Description?.Trim();

            if (string.IsNullOrWhiteSpace(targetType) ||
                string.IsNullOrWhiteSpace(targetId))
            {
                return BadRequest(new
                {
                    message = "Thiếu thông tin nội dung cần báo cáo."
                });
            }

            if (!AllowedTypes.Contains(targetType))
            {
                return BadRequest(new
                {
                    message = "Loại báo cáo không hợp lệ."
                });
            }

            if (string.IsNullOrWhiteSpace(reason) ||
                !AllowedReasons[targetType].Contains(reason))
            {
                return BadRequest(new
                {
                    message = "Lý do báo cáo không hợp lệ."
                });
            }

            if (description?.Length > 1000)
            {
                return BadRequest(new
                {
                    message = "Mô tả không được vượt quá 1000 ký tự."
                });
            }

            int? reportPageNumber = null;

            if (targetType == "book_page")
            {
                if (!dto.PageNumber.HasValue ||
                    dto.PageNumber.Value < 1)
                {
                    return BadRequest(new
                    {
                        message = "Số trang báo cáo không hợp lệ."
                    });
                }

                reportPageNumber = dto.PageNumber.Value;

                // targetId là ID sách theo payload của frontend.
                var bookExists = await _context.Books
                    .AsNoTracking()
                    .AnyAsync(
                        b => b.Id == targetId,
                        cancellationToken);

                if (!bookExists)
                {
                    return NotFound(new
                    {
                        message = "Không tìm thấy sách cần báo cáo."
                    });
                }

                // Nếu Pages có BookId và số trang thực tế,
                // hãy xác minh trang thuộc sách tại đây.
                // Không truy vấn Pages.Id bằng targetId,
                // vì targetId hiện là ID sách.
            }
            else if (targetType == "comment")
            {
                var commentExists = await _context.Comments
                    .AsNoTracking()
                    .AnyAsync(
                        c => c.Id == targetId,
                        cancellationToken);

                if (!commentExists)
                {
                    return NotFound(new
                    {
                        message = "Bình luận cần báo cáo không tồn tại."
                    });
                }
            }
            else if (targetType == "review")
            {
                var reviewExists = await _context.BookRatings
                    .AsNoTracking()
                    .AnyAsync(
                        r => r.Id == targetId,
                        cancellationToken);

                if (!reviewExists)
                {
                    return NotFound(new
                    {
                        message = "Đánh giá cần báo cáo không tồn tại."
                    });
                }
            }

            var alreadyReported = await _context.Reports
                .AsNoTracking()
                .AnyAsync(
                    r =>
                        r.UserId == userId &&
                        r.TargetType == targetType &&
                        r.TargetId == targetId &&
                        r.PageNumber == reportPageNumber &&
                        r.Status != "deleted",
                    cancellationToken);

            if (alreadyReported)
            {
                return Conflict(new
                {
                    message = "Bạn đã báo cáo nội dung này trước đó."
                });
            }

            var report = new Report
            {
                UserId = userId,
                TargetType = targetType,
                TargetId = targetId,
                PageNumber = reportPageNumber,
                Reason = reason,
                Description = string.IsNullOrWhiteSpace(description)
                    ? null
                    : description,
                Status = "pending",
                IsResolved = false,
                CreatedAt = DateTime.UtcNow
            };

            _context.Reports.Add(report);

            await _context.SaveChangesAsync(cancellationToken);

            await TryLogActivityAsync(
                report,
                cancellationToken);

            return Ok(new
            {
                message = "Báo cáo đã được gửi thành công.",
                reportId = report.Id
            });
        }

        // GET: /api/reports/my
        [HttpGet("my")]
        public async Task<IActionResult> GetMyReports(
            CancellationToken cancellationToken = default)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    message = "Bạn cần đăng nhập để xem báo cáo."
                });
            }

            var reports = await _context.Reports
                .AsNoTracking()
                .Where(r =>
                    r.UserId == userId &&
                    r.TargetType != "forum_post" &&
                    r.Status != "deleted")
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new
                {
                    r.Id,
                    r.TargetType,
                    r.TargetId,
                    r.PageNumber,
                    r.Reason,
                    r.Description,
                    r.Status,
                    r.AdminNote,
                    r.CreatedAt
                })
                .ToListAsync(cancellationToken);

            return Ok(reports);
        }

        private async Task TryLogActivityAsync(
            Report report,
            CancellationToken cancellationToken)
        {
            try
            {
                var entityType = report.TargetType switch
                {
                    "book_page" => "BookPageReport",
                    "comment" => "CommentReport",
                    "review" => "BookReviewReport",
                    _ => "Report"
                };

                var newValues = new
                {
                    report.Id,
                    report.TargetType,
                    report.TargetId,
                    report.PageNumber,
                    report.Reason,
                    report.Status,
                    report.IsResolved
                };

                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                        UserName = User.Identity?.Name,
                        FullName = User.FindFirstValue("FullName"),
                        UserRole = User.FindFirstValue(ClaimTypes.Role),
                        Action = "Create",
                        Module = "Reports",
                        Description = $"Người dùng gửi báo cáo loại {report.TargetType}.",
                        EntityType = entityType,
                        EntityId = report.Id.ToString(),
                        EntityName = $"{report.TargetType}: {report.TargetId}",
                        NewValues = JsonSerializer.Serialize(newValues),
                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho báo cáo {ReportId}.",
                    report.Id);
            }
        }
    }
}
