using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Forum;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Quản lý bài viết và bình luận trên diễn đàn.
    ///
    /// Quyền:
    /// - Admin
    /// - Staff
    ///
    /// Lưu ý:
    /// - Chỉ sử dụng xóa mềm.
    /// - Không xóa vĩnh viễn để bảo toàn lịch sử bài viết,
    ///   báo cáo vi phạm và dữ liệu kiểm duyệt.
    /// </summary>
    public class ForumPostsAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ForumPostsAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        private const int DefaultPageSize = 30;
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;

        public ForumPostsAdminController(
            AppDbContext context,
            ILogger<ForumPostsAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _activityLogService = activityLogService ?? throw new ArgumentNullException(nameof(activityLogService));
        }

        /// <summary>
        /// Ghi nhật ký thay đổi trạng thái bài viết.
        /// Lỗi ghi nhật ký không làm ảnh hưởng đến nghiệp vụ chính.
        /// </summary>
        private async Task LogForumPostActivityAsync(
            string postId,
            string action,
            string description,
            object oldValues,
            object newValues)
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
                        Module = "ForumPosts",
                        Description = description,

                        EntityType = "ForumPost",
                        EntityId = postId,
                        EntityName = "Bài viết diễn đàn",

                        OldValues = JsonSerializer.Serialize(oldValues),
                        NewValues = JsonSerializer.Serialize(newValues),

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký {Action} bài viết diễn đàn {PostId}.",
                    action,
                    postId);
            }
        }


        // ============================================================
        // DANH SÁCH BÀI VIẾT / BÌNH LUẬN
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Posts.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            bool? isDeleted,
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
            // QUERY CƠ SỞ
            // ========================================================

            var query = _context.ForumPosts
                .AsNoTracking()
                .Include(p => p.User)
                .Include(p => p.Topic)
                .AsQueryable();


            // ========================================================
            // TÌM KIẾM
            //
            // Tìm theo:
            // - Nội dung bài viết
            // - Tên người đăng
            // - Tiêu đề chủ đề
            // ========================================================

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var searchKeyword = keyword;

                query = query.Where(p =>
                    EF.Functions.Like(
                        p.Content,
                        $"%{searchKeyword}%")
                    ||
                    (
                        p.User != null &&
                        EF.Functions.Like(
                            p.User.FullName,
                            $"%{searchKeyword}%")
                    )
                    ||
                    (
                        p.Topic != null &&
                        EF.Functions.Like(
                            p.Topic.Title,
                            $"%{searchKeyword}%")
                    ));
            }


            // ========================================================
            // LỌC TRẠNG THÁI
            // ========================================================

            if (isDeleted.HasValue)
            {
                query = query.Where(
                    p => p.IsDeleted == isDeleted.Value);
            }


            // ========================================================
            // TỔNG SỐ BẢN GHI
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
            // LẤY DỮ LIỆU
            // ========================================================

            var posts = await query
                .OrderByDescending(p => p.CreatedAt)
                .ThenByDescending(p => p.Id)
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
            ViewBag.IsDeleted = isDeleted;


            return View(posts);
        }


        // ============================================================
        // XÓA MỀM BÀI VIẾT / BÌNH LUẬN
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Posts.Delete")]
        public async Task<IActionResult> SoftDelete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã bài viết không hợp lệ."
                });
            }


            var post = await _context.ForumPosts
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);


            if (post == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy bài viết."
                });
            }


            // ========================================================
            // ĐÃ XÓA
            // ========================================================

            if (post.IsDeleted)
            {
                return Json(new
                {
                    success = true,
                    isDeleted = true,
                    message = "Bài viết đã được xóa trước đó."
                });
            }


            // ========================================================
            // XÓA MỀM
            // ========================================================

            var oldValues = new
            {
                post.IsDeleted,
                Status = post.Status.ToString(),
                post.UpdatedAt
            };

            post.IsDeleted = true;

            post.Status = PostStatus.Deleted;

            post.UpdatedAt = DateTime.UtcNow;


            // ========================================================
            // KHÔNG CẬP NHẬT ReplyCount TẠI ĐÂY
            //
            // ForumTopicsAdminController tính ReplyCount thực tế
            // từ ForumPosts còn hoạt động.
            //
            // Việc cộng/trừ thủ công tại nhiều controller có thể
            // gây sai số khi dữ liệu được thay đổi từ nhiều nơi.
            // ========================================================

            await _context.SaveChangesAsync(
                cancellationToken);

            await LogForumPostActivityAsync(
                post.Id,
                "Delete",
                "Xóa mềm bài viết diễn đàn.",
                oldValues,
                new
                {
                    post.IsDeleted,
                    Status = post.Status.ToString(),
                    post.UpdatedAt
                });

            return Json(new
            {
                success = true,
                isDeleted = true,
                message = "Đã xóa bài viết."
            });
        }


        // ============================================================
        // KHÔI PHỤC BÀI VIẾT / BÌNH LUẬN
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Posts.Restore")]
        public async Task<IActionResult> Restore(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã bài viết không hợp lệ."
                });
            }


            var post = await _context.ForumPosts
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);


            if (post == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy bài viết."
                });
            }


            // ========================================================
            // CHƯA XÓA
            // ========================================================

            if (!post.IsDeleted)
            {
                return Json(new
                {
                    success = true,
                    isDeleted = false,
                    message = "Bài viết đang ở trạng thái hoạt động."
                });
            }


            // ========================================================
            // KHÔI PHỤC
            // ========================================================

            var oldValues = new
            {
                post.IsDeleted,
                Status = post.Status.ToString(),
                post.UpdatedAt
            };

            post.IsDeleted = false;

            post.Status = PostStatus.Active;

            post.UpdatedAt = DateTime.UtcNow;


            await _context.SaveChangesAsync(
                cancellationToken);

            await LogForumPostActivityAsync(
                post.Id,
                "Restore",
                "Khôi phục bài viết diễn đàn.",
                oldValues,
                new
                {
                    post.IsDeleted,
                    Status = post.Status.ToString(),
                    post.UpdatedAt
                });

            return Json(new
            {
                success = true,
                isDeleted = false,
                message = "Đã khôi phục bài viết."
            });
        }


        // ============================================================
        // XÓA VĨNH VIỄN
        // ============================================================
        //
        // KHÓA CHỨC NĂNG.
        //
        // Không xóa trực tiếp ForumPost vì ForumPost có thể liên quan:
        // - ForumPostReaction
        // - ForumReport
        // - Reply/Parent
        //
        // Đồng thời cần bảo toàn lịch sử kiểm duyệt.
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Posts.PermanentDelete")]
        public async Task<IActionResult> PermanentDelete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã bài viết không hợp lệ."
                });
            }


            var postExists = await _context.ForumPosts
                .AsNoTracking()
                .AnyAsync(
                    p => p.Id == id,
                    cancellationToken);


            if (!postExists)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy bài viết."
                });
            }


            _logger.LogWarning(
                "Yêu cầu xóa vĩnh viễn bài viết {PostId} bị từ chối vì chức năng này đã bị khóa.",
                id);


            return BadRequest(new
            {
                success = false,
                message =
                    "Chức năng xóa vĩnh viễn bài viết đang được khóa để bảo toàn lịch sử bài viết, phản hồi và báo cáo vi phạm. Hãy sử dụng Xóa bài viết."
            });
        }
    }
}