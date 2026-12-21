using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using System.Text.Json;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class ReportsAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ReportsAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        private const int DefaultPageSize = 20;
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;

        // =========================================================
        // CHỈ REPORTS ADMIN QUẢN LÝ 3 LOẠI BÁO CÁO
        // =========================================================
        // Báo cáo forum_post được quản lý riêng bằng ForumReport.
        private static readonly string[] AllowedTargetTypes =
        {
            "book_page",
            "comment",
            "review"
        };

        public ReportsAdminController(
            AppDbContext context,
            ILogger<ReportsAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // DANH SÁCH BÁO CÁO
        // =========================================================
        [HttpGet]
        [Authorize(Policy = "Permission:Reports.View")]
        public async Task<IActionResult> Index(
            string? status,
            int page = 1,
            int pageSize = DefaultPageSize,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize);

            // -----------------------------------------------------
            // Chỉ cho phép 3 loại báo cáo của ReportsAdmin
            // -----------------------------------------------------
            if (!string.IsNullOrWhiteSpace(status) &&
                !AllowedTargetTypes.Contains(
                    status,
                    StringComparer.OrdinalIgnoreCase))
            {
                status = null;
            }

            // -----------------------------------------------------
            // Query gốc
            // -----------------------------------------------------
            // Không lấy:
            // - forum_post
            // - deleted
            // -----------------------------------------------------
            var baseQuery = _context.Reports
                .AsNoTracking()
                .Where(r =>
                    r.Status != "deleted" &&
                    AllowedTargetTypes.Contains(r.TargetType));

            // -----------------------------------------------------
            // Đếm số lượng theo từng loại
            // -----------------------------------------------------
            var counts = await baseQuery
                .GroupBy(r => r.TargetType)
                .Select(g => new
                {
                    Type = g.Key,
                    Count = g.Count()
                })
                .ToListAsync(cancellationToken);

            ViewBag.CountBookPage =
                counts.FirstOrDefault(
                    x => x.Type == "book_page")?.Count ?? 0;

            ViewBag.CountComment =
                counts.FirstOrDefault(
                    x => x.Type == "comment")?.Count ?? 0;

            ViewBag.CountReview =
                counts.FirstOrDefault(
                    x => x.Type == "review")?.Count ?? 0;

            // Giữ lại để tương thích với view cũ nếu còn tham chiếu.
            // ReportsAdmin hiện không quản lý forum_post.
            ViewBag.CountForumPost = 0;

            // -----------------------------------------------------
            // Lọc theo loại nội dung
            // -----------------------------------------------------
            var query = baseQuery;

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(
                    r => r.TargetType == status);
            }

            // -----------------------------------------------------
            // Tổng số bản ghi
            // -----------------------------------------------------
            var total = await query
                .CountAsync(cancellationToken);

            // -----------------------------------------------------
            // Tổng số trang
            // -----------------------------------------------------
            var totalPages = total == 0
                ? 0
                : (int)Math.Ceiling(
                    total / (double)pageSize);

            // -----------------------------------------------------
            // Nếu page vượt quá trang cuối
            // -----------------------------------------------------
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            // -----------------------------------------------------
            // Lấy dữ liệu
            // -----------------------------------------------------
            var reports = await query
                .OrderByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // -----------------------------------------------------
            // ViewBag
            // -----------------------------------------------------
            ViewBag.Total = total;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = totalPages;
            ViewBag.Status = status;

            return View(reports);
        }

        // =========================================================
        // CHI TIẾT BÁO CÁO
        // =========================================================
        [HttpGet]
        [Authorize(Policy = "Permission:Reports.View")]
        public async Task<IActionResult> Details(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            // -----------------------------------------------------
            // Lấy báo cáo
            // -----------------------------------------------------
            var report = await _context.Reports
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);

            if (report == null)
            {
                _logger.LogWarning(
                    "Report not found: {ReportId}",
                    id);

                return NotFound();
            }

            // -----------------------------------------------------
            // Không cho ReportsAdmin xử lý forum_post
            // -----------------------------------------------------
            if (!AllowedTargetTypes.Contains(
                    report.TargetType,
                    StringComparer.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Report {ReportId} has unsupported target type {TargetType}.",
                    report.Id,
                    report.TargetType);

                return NotFound();
            }

            // -----------------------------------------------------
            // Lấy nội dung được báo cáo
            // -----------------------------------------------------
            // Dùng ReportTargetViewModel DTO thống nhất
            // cho cả:
            // - comment
            // - review
            // - book_page
            //
            // Không dùng anonymous object / dynamic.
            // -----------------------------------------------------
            ReportTargetViewModel? targetContent = null;

            switch (report.TargetType)
            {
                // =================================================
                // BÌNH LUẬN
                // =================================================
                case "comment":
                    {
                        targetContent = await _context.Comments
                            .AsNoTracking()
                            .Where(c => c.Id == report.TargetId)
                            .Select(c => new ReportTargetViewModel
                            {
                                Type = "comment",
                                Id = c.Id,
                                Content = c.Content,
                                UserId = c.UserId,
                                CreatedAt = c.CreatedAt,

                                PageNumber = null,
                                Rating = null,
                                Review = null,
                                IsHidden = null
                            })
                            .FirstOrDefaultAsync(
                                cancellationToken);

                        break;
                    }

                // =================================================
                // ĐÁNH GIÁ
                // =================================================
                case "review":
                    {
                        targetContent = await _context.BookRatings
                            .AsNoTracking()
                            .Where(r => r.Id == report.TargetId)
                            .Select(r => new ReportTargetViewModel
                            {
                                Type = "review",
                                Id = r.Id,
                                Content = null,
                                UserId = r.UserId,
                                CreatedAt = r.CreatedAt,

                                PageNumber = null,
                                Rating = r.Rating,
                                Review = r.Review,
                                IsHidden = r.IsHidden
                            })
                            .FirstOrDefaultAsync(
                                cancellationToken);

                        break;
                    }

                // =================================================
                // TRANG SÁCH
                // =================================================
                case "book_page":
                    {
                        targetContent = await _context.Pages
                            .AsNoTracking()
                            .Where(p => p.Id == report.TargetId)
                            .Select(p => new ReportTargetViewModel
                            {
                                Type = "book_page",
                                Id = p.Id,
                                Content = p.Content,
                                UserId = null,
                                CreatedAt = DateTime.MinValue,

                                PageNumber = p.PageNumber,
                                Rating = null,
                                Review = null,
                                IsHidden = null
                            })
                            .FirstOrDefaultAsync(
                                cancellationToken);

                        break;
                    }
            }

            // -----------------------------------------------------
            // ViewBag
            // -----------------------------------------------------
            // View vẫn có thể nhận DTO thông qua ViewBag.
            // Quan trọng là DTO là public class nên Razor cast
            // được về đúng kiểu, không còn anonymous object.
            // -----------------------------------------------------
            ViewBag.TargetContent = targetContent;
            ViewBag.TargetMissing = targetContent == null;

            return View(report);
        }

        // =========================================================
        // XỬ LÝ BÁO CÁO
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Reports.Resolve")]
        public async Task<IActionResult> Resolve(
            int id,
            ResolveReportDto dto,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                TempData["Error"] =
                    "Mã báo cáo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            if (!ModelState.IsValid)
            {
                TempData["Error"] =
                    "Dữ liệu xử lý báo cáo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Chỉ cho phép 2 trạng thái xử lý
            // -----------------------------------------------------
            var newStatus = dto.Status?
                .Trim()
                .ToLowerInvariant();

            if (newStatus != "resolved" &&
                newStatus != "rejected")
            {
                TempData["Error"] =
                    "Trạng thái xử lý báo cáo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Lấy báo cáo
            // -----------------------------------------------------
            var report = await _context.Reports
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);

            if (report == null)
            {
                _logger.LogWarning(
                    "Resolve report failed. Report not found: {ReportId}",
                    id);

                return NotFound();
            }

            // -----------------------------------------------------
            // Không xử lý báo cáo đã xóa
            // -----------------------------------------------------
            if (report.Status == "deleted")
            {
                TempData["Error"] =
                    "Báo cáo đã bị xóa và không thể xử lý.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Không xử lý lại báo cáo đã xử lý
            // -----------------------------------------------------
            if (report.IsResolved)
            {
                TempData["Error"] =
                    "Báo cáo đã được xử lý trước đó.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Kiểm tra loại báo cáo
            // -----------------------------------------------------
            if (!AllowedTargetTypes.Contains(
                    report.TargetType,
                    StringComparer.OrdinalIgnoreCase))
            {
                TempData["Error"] =
                    "Loại báo cáo không thuộc khu vực quản lý này.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Người xử lý
            // -----------------------------------------------------
            var adminId =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)?.Value;

            // -----------------------------------------------------
            // Ghi chú
            // -----------------------------------------------------
            var adminNote = dto.AdminNote?.Trim();

            if (!string.IsNullOrWhiteSpace(adminNote) &&
                adminNote.Length > 1000)
            {
                adminNote = adminNote[..1000];
            }

            // -----------------------------------------------------
            // Cập nhật
            // -----------------------------------------------------
            var oldValues = new
            {
                report.Status,
                report.AdminNote,
                report.IsResolved,
                report.ResolvedAt,
                report.ResolvedBy
            };

            report.Status = newStatus;

            report.AdminNote =
                string.IsNullOrWhiteSpace(adminNote)
                    ? null
                    : adminNote;

            report.IsResolved = true;
            report.ResolvedAt = DateTime.UtcNow;
            report.ResolvedBy = adminId;

            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogReportActivityAsync(
                    action: newStatus == "resolved" ? "Resolve" : "Reject",
                    report: report,
                    description: newStatus == "resolved"
                        ? "Đã xử lý báo cáo."
                        : "Đã từ chối báo cáo.",
                    oldValues: oldValues,
                    newValues: new
                    {
                        report.Status,
                        report.AdminNote,
                        report.IsResolved,
                        report.ResolvedAt,
                        report.ResolvedBy
                    });

                _logger.LogInformation(
                    "Report {ReportId} resolved with status {Status} by {AdminId}.",
                    report.Id,
                    report.Status,
                    adminId);

                TempData["Success"] =
                    newStatus == "resolved"
                        ? "Báo cáo đã được xử lý."
                        : "Báo cáo đã được từ chối.";
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrency error while resolving report {ReportId}.",
                    id);

                TempData["Error"] =
                    "Báo cáo vừa được xử lý bởi người khác. Vui lòng tải lại trang.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error resolving report {ReportId}.",
                    id);

                TempData["Error"] =
                    "Đã xảy ra lỗi khi xử lý báo cáo.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // XÓA BÁO CÁO - SOFT DELETE
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Reports.Delete")]
        public async Task<IActionResult> Delete(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                TempData["Error"] =
                    "Mã báo cáo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Lấy báo cáo
            // -----------------------------------------------------
            var report = await _context.Reports
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);

            if (report == null)
            {
                _logger.LogWarning(
                    "Delete report failed. Report not found: {ReportId}",
                    id);

                return NotFound();
            }

            // -----------------------------------------------------
            // Nếu đã xóa rồi
            // -----------------------------------------------------
            if (report.Status == "deleted")
            {
                TempData["Error"] =
                    "Báo cáo đã được xóa trước đó.";

                return RedirectToAction(nameof(Index));
            }

            // -----------------------------------------------------
            // Người thực hiện
            // -----------------------------------------------------
            var adminId =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)?.Value;

            try
            {
                // -------------------------------------------------
                // Soft delete
                //
                // Không xóa vật lý khỏi database.
                // -------------------------------------------------
                var oldValues = new
                {
                    report.Status,
                    report.IsResolved,
                    report.ResolvedAt,
                    report.ResolvedBy
                };

                report.Status = "deleted";
                report.IsResolved = true;
                report.ResolvedAt = DateTime.UtcNow;
                report.ResolvedBy = adminId;

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogReportActivityAsync(
                    action: "Delete",
                    report: report,
                    description: "Đã chuyển báo cáo sang trạng thái xóa mềm.",
                    oldValues: oldValues,
                    newValues: new
                    {
                        report.Status,
                        report.IsResolved,
                        report.ResolvedAt,
                        report.ResolvedBy
                    });

                _logger.LogInformation(
                    "Report {ReportId} soft-deleted by {AdminId}.",
                    report.Id,
                    adminId);

                TempData["Success"] =
                    "Báo cáo đã được xóa.";
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrency error while deleting report {ReportId}.",
                    id);

                TempData["Error"] =
                    "Báo cáo vừa được thay đổi bởi người khác. Vui lòng tải lại trang.";
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error deleting report {ReportId}.",
                    id);

                TempData["Error"] =
                    "Không thể xóa báo cáo.";
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Ghi nhật ký hoạt động nhưng không để lỗi ActivityLogs ảnh hưởng
        /// đến nghiệp vụ xử lý báo cáo.
        /// </summary>
        private async Task LogReportActivityAsync(
            string action,
            Report report,
            string description,
            object? oldValues,
            object? newValues)
        {
            try
            {
                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                            ?? User.FindFirstValue("sub")
                            ?? User.FindFirstValue("userId")
                            ?? User.FindFirstValue("UserId"),
                        UserName = User.Identity?.Name,
                        FullName = User.FindFirstValue("FullName"),
                        UserRole = User.FindFirstValue(ClaimTypes.Role),
                        Action = action,
                        Module = "Reports",
                        Description = description,
                        EntityType = "Report",
                        EntityId = report.Id.ToString(),
                        EntityName = $"Báo cáo #{report.Id}",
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
                    "Không thể ghi ActivityLog cho báo cáo {ReportId}, action {Action}.",
                    report.Id,
                    action);
            }
        }
    }
}