using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Forum;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Quản lý báo cáo vi phạm trên diễn đàn.
    ///
    /// Quyền:
    /// - Admin
    /// - Staff
    ///
    /// Nguyên tắc:
    /// - Không xóa vĩnh viễn báo cáo.
    /// - Báo cáo luôn được giữ lại để phục vụ lịch sử kiểm duyệt.
    /// - Khi xử lý báo cáo phải lưu người xử lý, thời gian và ghi chú.
    /// - Việc xóa/khôi phục bài viết được thực hiện riêng trên ForumPost.
    /// </summary>
    public class ForumReportsAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ForumReportsAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        private const int DefaultPageSize = 20;
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;

        public ForumReportsAdminController(
            AppDbContext context,
            ILogger<ForumReportsAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _activityLogService = activityLogService ?? throw new ArgumentNullException(nameof(activityLogService));
        }

        private async Task LogForumReportActivityAsync(
            string action,
            string description,
            string entityType,
            string entityId,
            string? entityName,
            object? oldValues,
            object? newValues)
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
                        Module = "ForumReports",
                        Description = description,

                        EntityType = entityType,
                        EntityId = entityId,
                        EntityName = entityName,

                        OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                        NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Không để lỗi ghi nhật ký ảnh hưởng đến nghiệp vụ kiểm duyệt.
                _logger.LogError(ex, "Không thể ghi ActivityLog cho báo cáo diễn đàn {ReportId}.", entityId);
            }
        }


        // ============================================================
        // DANH SÁCH BÁO CÁO
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Reports.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            ForumReportStatus? status,
            int page = 1,
            int pageSize = DefaultPageSize,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize);

            keyword = string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();


            // ========================================================
            // QUERY
            // ========================================================

            var query = _context.ForumReports
                .AsNoTracking()
                .Include(r => r.Post)
                    .ThenInclude(p => p!.User)
                .Include(r => r.Post)
                    .ThenInclude(p => p!.Topic)
                .Include(r => r.ReporterUser)
                .AsQueryable();


            // ========================================================
            // TÌM KIẾM
            //
            // Tìm theo:
            // - Lý do báo cáo
            // - Mô tả
            // - Người báo cáo
            // - Nội dung bài viết
            // - Tiêu đề chủ đề
            // ========================================================

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var searchKeyword = keyword;

                query = query.Where(r =>
                    EF.Functions.Like(
                        r.Reason,
                        $"%{searchKeyword}%")
                    ||
                    (
                        r.Description != null &&
                        EF.Functions.Like(
                            r.Description,
                            $"%{searchKeyword}%")
                    )
                    ||
                    (
                        r.ReporterUser != null &&
                        EF.Functions.Like(
                            r.ReporterUser.FullName,
                            $"%{searchKeyword}%")
                    )
                    ||
                    (
                        r.Post != null &&
                        EF.Functions.Like(
                            r.Post.Content,
                            $"%{searchKeyword}%")
                    )
                    ||
                    (
                        r.Post != null &&
                        r.Post.Topic != null &&
                        EF.Functions.Like(
                            r.Post.Topic.Title,
                            $"%{searchKeyword}%")
                    ));
            }


            // ========================================================
            // LỌC TRẠNG THÁI
            // ========================================================

            if (status.HasValue)
            {
                query = query.Where(
                    r => r.Status == status.Value);
            }


            // ========================================================
            // TỔNG SỐ BÁO CÁO
            // ========================================================

            var totalItems = await query
                .CountAsync(cancellationToken);


            var totalPages = totalItems == 0
                ? 0
                : (int)Math.Ceiling(
                    totalItems / (double)pageSize);


            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }


            // ========================================================
            // LẤY DANH SÁCH
            //
            // Báo cáo chờ xử lý được đưa lên trước.
            // Sau đó sắp xếp theo thời gian mới nhất.
            // ========================================================

            var reports = await query
                .OrderBy(r => r.Status == ForumReportStatus.Pending ? 0 : 1)
                .ThenByDescending(r => r.CreatedAt)
                .ThenByDescending(r => r.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);


            // ========================================================
            // VIEWBAG
            // ========================================================

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;
            ViewBag.PageSize = pageSize;

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;


            return View(reports);
        }


        // ============================================================
        // CHI TIẾT BÁO CÁO
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Reports.View")]
        public async Task<IActionResult> Details(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }


            var report = await _context.ForumReports
                .AsNoTracking()
                .Include(r => r.ReporterUser)
                .Include(r => r.Post)
                    .ThenInclude(p => p!.User)
                .Include(r => r.Post)
                    .ThenInclude(p => p!.Topic)
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);


            if (report == null)
            {
                return NotFound();
            }


            return View(report);
        }


        // ============================================================
        // ĐÁNH DẤU ĐÃ XEM XÉT
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Reports.Review")]
        public async Task<IActionResult> Review(
            string id,
            string? processNote,
            CancellationToken cancellationToken = default)
        {
            return await ProcessReport(
                id,
                ForumReportStatus.Reviewed,
                processNote,
                cancellationToken);
        }


        // ============================================================
        // TỪ CHỐI BÁO CÁO
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Reports.Reject")]
        public async Task<IActionResult> Reject(
            string id,
            string? processNote,
            CancellationToken cancellationToken = default)
        {
            return await ProcessReport(
                id,
                ForumReportStatus.Rejected,
                processNote,
                cancellationToken);
        }


        // ============================================================
        // GIẢI QUYẾT BÁO CÁO
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Reports.Resolve")]
        public async Task<IActionResult> Resolve(
            string id,
            string? processNote,
            CancellationToken cancellationToken = default)
        {
            return await ProcessReport(
                id,
                ForumReportStatus.Resolved,
                processNote,
                cancellationToken);
        }


        // ============================================================
        // XỬ LÝ BÁO CÁO
        // ============================================================

        private async Task<IActionResult> ProcessReport(
            string id,
            ForumReportStatus newStatus,
            string? processNote,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã báo cáo không hợp lệ."
                });
            }


            var report = await _context.ForumReports
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);


            if (report == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy báo cáo."
                });
            }


            // ========================================================
            // KIỂM TRA TRẠNG THÁI
            // ========================================================

            if (report.Status != ForumReportStatus.Pending &&
                newStatus == ForumReportStatus.Reviewed)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Báo cáo này đã được xử lý trước đó."
                });
            }


            // ========================================================
            // CHUẨN HÓA GHI CHÚ
            // ========================================================

            processNote = string.IsNullOrWhiteSpace(processNote)
                ? null
                : processNote.Trim();


            if (processNote != null &&
                processNote.Length > 1000)
            {
                processNote = processNote[..1000];
            }


            // ========================================================
            // NGƯỜI XỬ LÝ
            // ========================================================

            var processedBy =
                User.Identity?.Name;

            if (string.IsNullOrWhiteSpace(processedBy))
            {
                processedBy = "Staff";
            }


            // ========================================================
            // CẬP NHẬT
            // ========================================================

            var oldValues = new
            {
                Status = report.Status.ToString(),
                report.ProcessedBy,
                report.ProcessedAt,
                report.ProcessNote
            };

            report.Status = newStatus;

            report.ProcessedBy = processedBy;

            report.ProcessedAt = DateTime.UtcNow;

            report.ProcessNote = processNote;


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi đồng thời khi xử lý báo cáo {ReportId}.",
                    id);

                return Conflict(new
                {
                    success = false,
                    message =
                        "Báo cáo vừa được thay đổi bởi người khác. Vui lòng tải lại trang và thử lại."
                });
            }


            await LogForumReportActivityAsync(
                action: newStatus switch
                {
                    ForumReportStatus.Reviewed => "Review",
                    ForumReportStatus.Rejected => "Reject",
                    ForumReportStatus.Resolved => "Resolve",
                    _ => "Update"
                },
                description: "Cập nhật trạng thái xử lý báo cáo vi phạm diễn đàn.",
                entityType: "ForumReport",
                entityId: report.Id,
                entityName: $"Báo cáo vi phạm {report.Id}",
                oldValues: oldValues,
                newValues: new
                {
                    Status = report.Status.ToString(),
                    report.ProcessedBy,
                    report.ProcessedAt,
                    report.ProcessNote
                });

            var message = newStatus switch
            {
                ForumReportStatus.Reviewed =>
                    "Đã đánh dấu báo cáo là Đã xem xét.",

                ForumReportStatus.Rejected =>
                    "Đã từ chối báo cáo.",

                ForumReportStatus.Resolved =>
                    "Đã đánh dấu báo cáo là Đã xử lý.",

                _ =>
                    "Đã cập nhật báo cáo."
            };


            return Json(new
            {
                success = true,
                status = newStatus.ToString(),
                message
            });
        }


        // ============================================================
        // ẨN / XÓA MỀM BÀI VIẾT BỊ BÁO CÁO
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Reports.HidePost")]
        public async Task<IActionResult> HidePost(
            string id,
            string? processNote,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã báo cáo không hợp lệ."
                });
            }


            var report = await _context.ForumReports
                .Include(r => r.Post)
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);


            if (report == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy báo cáo."
                });
            }


            if (report.Post == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Bài viết liên quan đến báo cáo không còn tồn tại."
                });
            }


            // ========================================================
            // XÓA MỀM BÀI VIẾT
            // ========================================================

            var oldValues = new
            {
                ReportStatus = report.Status.ToString(),
                PostIsDeleted = report.Post.IsDeleted,
                PostStatus = report.Post.Status.ToString(),
                report.Post.UpdatedAt,
                report.ProcessedBy,
                report.ProcessedAt,
                report.ProcessNote
            };

            report.Post.IsDeleted = true;

            report.Post.Status = PostStatus.Deleted;

            report.Post.UpdatedAt = DateTime.UtcNow;


            // ========================================================
            // ĐỒNG THỜI ĐÁNH DẤU BÁO CÁO ĐÃ XỬ LÝ
            // ========================================================

            report.Status =
                ForumReportStatus.Resolved;


            report.ProcessedBy =
                User.Identity?.Name ?? "Staff";


            report.ProcessedAt =
                DateTime.UtcNow;


            processNote = string.IsNullOrWhiteSpace(processNote)
                ? "Đã ẩn bài viết sau khi xử lý báo cáo."
                : processNote.Trim();


            if (processNote.Length > 1000)
            {
                processNote = processNote[..1000];
            }


            report.ProcessNote =
                processNote;


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi đồng thời khi ẩn bài viết của báo cáo {ReportId}.",
                    id);

                return Conflict(new
                {
                    success = false,
                    message =
                        "Dữ liệu vừa được thay đổi bởi người khác. Vui lòng tải lại trang."
                });
            }


            await LogForumReportActivityAsync(
                action: "HidePost",
                description: "Ẩn bài viết vi phạm và đánh dấu báo cáo là đã xử lý.",
                entityType: "ForumReport",
                entityId: report.Id,
                entityName: $"Báo cáo vi phạm {report.Id}",
                oldValues: oldValues,
                newValues: new
                {
                    ReportStatus = report.Status.ToString(),
                    PostId = report.Post.Id,
                    PostIsDeleted = report.Post.IsDeleted,
                    PostStatus = report.Post.Status.ToString(),
                    report.Post.UpdatedAt,
                    report.ProcessedBy,
                    report.ProcessedAt,
                    report.ProcessNote
                });

            return Json(new
            {
                success = true,
                isDeleted = true,
                status = ForumReportStatus.Resolved.ToString(),
                message =
                    "Đã ẩn bài viết và đánh dấu báo cáo là Đã xử lý."
            });
        }


        // ============================================================
        // KHÔI PHỤC BÀI VIẾT
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Posts.Restore")]
        public async Task<IActionResult> RestorePost(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã báo cáo không hợp lệ."
                });
            }


            var report = await _context.ForumReports
                .Include(r => r.Post)
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);


            if (report == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy báo cáo."
                });
            }


            if (report.Post == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Bài viết liên quan đến báo cáo không còn tồn tại."
                });
            }


            if (!report.Post.IsDeleted)
            {
                return Json(new
                {
                    success = true,
                    isDeleted = false,
                    message =
                        "Bài viết đang ở trạng thái hoạt động."
                });
            }


            // ========================================================
            // KHÔI PHỤC BÀI VIẾT
            // ========================================================

            var oldValues = new
            {
                PostIsDeleted = report.Post.IsDeleted,
                PostStatus = report.Post.Status.ToString(),
                report.Post.UpdatedAt
            };

            report.Post.IsDeleted = false;

            report.Post.Status = PostStatus.Active;

            report.Post.UpdatedAt = DateTime.UtcNow;


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi đồng thời khi khôi phục bài viết của báo cáo {ReportId}.",
                    id);

                return Conflict(new
                {
                    success = false,
                    message =
                        "Dữ liệu vừa được thay đổi bởi người khác. Vui lòng tải lại trang."
                });
            }


            await LogForumReportActivityAsync(
                action: "RestorePost",
                description: "Khôi phục bài viết liên quan đến báo cáo vi phạm.",
                entityType: "ForumPost",
                entityId: report.Post.Id,
                entityName: $"Bài viết {report.Post.Id}",
                oldValues: oldValues,
                newValues: new
                {
                    PostIsDeleted = report.Post.IsDeleted,
                    PostStatus = report.Post.Status.ToString(),
                    report.Post.UpdatedAt,
                    RelatedReportId = report.Id
                });

            return Json(new
            {
                success = true,
                isDeleted = false,
                message = "Đã khôi phục bài viết."
            });
        }


        // ============================================================
        // ĐÁNH DẤU LẠI CHỜ XỬ LÝ
        //
        // Dùng trong trường hợp Staff đã xử lý nhầm hoặc cần
        // chuyển báo cáo quay lại hàng đợi kiểm duyệt.
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Reports.Reopen")]
        public async Task<IActionResult> Reopen(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã báo cáo không hợp lệ."
                });
            }


            var report = await _context.ForumReports
                .FirstOrDefaultAsync(
                    r => r.Id == id,
                    cancellationToken);


            if (report == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy báo cáo."
                });
            }


            var oldValues = new
            {
                Status = report.Status.ToString(),
                report.ProcessedBy,
                report.ProcessedAt,
                report.ProcessNote
            };

            report.Status =
                ForumReportStatus.Pending;

            report.ProcessedBy = null;

            report.ProcessedAt = null;

            report.ProcessNote = null;


            await _context.SaveChangesAsync(
                cancellationToken);

            await LogForumReportActivityAsync(
                action: "Reopen",
                description: "Đưa báo cáo vi phạm trở lại trạng thái chờ xử lý.",
                entityType: "ForumReport",
                entityId: report.Id,
                entityName: $"Báo cáo vi phạm {report.Id}",
                oldValues: oldValues,
                newValues: new
                {
                    Status = report.Status.ToString(),
                    report.ProcessedBy,
                    report.ProcessedAt,
                    report.ProcessNote
                });

            return Json(new
            {
                success = true,
                status = ForumReportStatus.Pending.ToString(),
                message = "Đã đưa báo cáo trở lại trạng thái Chờ xử lý."
            });
        }
    }
}