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
    /// Quản lý chủ đề diễn đàn dành cho Admin và Staff.
    /// </summary>
    public class ForumTopicsAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ForumTopicsAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        private const int DefaultPageSize = 20;
        private const int MinPageSize = 5;
        private const int MaxPageSize = 100;

        public ForumTopicsAdminController(
            AppDbContext context,
            ILogger<ForumTopicsAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        private async Task LogForumTopicActivityAsync(
            string action,
            string description,
            string entityType,
            string? entityId,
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
                        Module = "ForumTopics",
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
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký hoạt động diễn đàn. Action: {Action}, EntityId: {EntityId}",
                    action,
                    entityId);
            }
        }

        // ============================================================
        // DANH SÁCH CHỦ ĐỀ
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Topics.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            bool? isDeleted,
            bool? isLocked,
            bool? isPinned,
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

            var query = _context.ForumTopics
                .AsNoTracking()
                .Include(t => t.User)
                .Include(t => t.Book)
                .AsQueryable();

            // ========================================================
            // TÌM KIẾM
            // ========================================================

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var searchKeyword = keyword;

                query = query.Where(t =>
                    EF.Functions.Like(
                        t.Title,
                        $"%{searchKeyword}%")
                    ||
                    (
                        t.User != null &&
                        EF.Functions.Like(
                            t.User.FullName,
                            $"%{searchKeyword}%")
                    )
                );
            }

            // ========================================================
            // LỌC TRẠNG THÁI
            // ========================================================

            if (isDeleted.HasValue)
            {
                query = query.Where(
                    t => t.IsDeleted == isDeleted.Value);
            }

            if (isLocked.HasValue)
            {
                query = query.Where(
                    t => t.IsLocked == isLocked.Value);
            }

            if (isPinned.HasValue)
            {
                query = query.Where(
                    t => t.IsPinned == isPinned.Value);
            }

            // ========================================================
            // SẮP XẾP
            // ========================================================

            query = query
                .OrderByDescending(t => t.IsPinned)
                .ThenByDescending(t => t.LastActivityAt)
                .ThenByDescending(t => t.CreatedAt)
                .ThenBy(t => t.Id);

            // ========================================================
            // TỔNG SỐ
            // ========================================================

            var totalItems = await query
                .CountAsync(cancellationToken);

            var totalPages = totalItems == 0
                ? 0
                : (int)Math.Ceiling(
                    totalItems / (double)pageSize);

            // ========================================================
            // ĐIỀU CHỈNH TRANG
            // ========================================================

            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            // ========================================================
            // LẤY DANH SÁCH
            //
            // Không Include Posts để tránh tải toàn bộ bài viết.
            // ========================================================

            var topics = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // ========================================================
            // TÍNH SỐ BÌNH LUẬN THỰC TẾ
            //
            // Chỉ tính:
            // - Chưa bị xóa
            // - Không phải bài mở đầu chủ đề
            //
            // Không phụ thuộc ReplyCount cũ trong DB.
            // ========================================================

            if (topics.Count > 0)
            {
                var topicIds = topics
                    .Select(t => t.Id)
                    .ToList();

                var replyCounts = await _context.ForumPosts
                    .AsNoTracking()
                    .Where(p =>
                        topicIds.Contains(p.TopicId) &&
                        !p.IsDeleted &&
                        !p.IsTopicStarter)
                    .GroupBy(p => p.TopicId)
                    .Select(g => new
                    {
                        TopicId = g.Key,
                        ReplyCount = g.Count()
                    })
                    .ToDictionaryAsync(
                        x => x.TopicId,
                        x => x.ReplyCount,
                        cancellationToken);

                // ====================================================
                // LẤY LƯỢT THÍCH CỦA BÀI MỞ ĐẦU
                // ====================================================

                var firstPostLikes = await _context.ForumPosts
                    .AsNoTracking()
                    .Where(p =>
                        topicIds.Contains(p.TopicId) &&
                        !p.IsDeleted &&
                        p.IsTopicStarter)
                    .GroupBy(p => p.TopicId)
                    .Select(g => new
                    {
                        TopicId = g.Key,

                        LikeCount = g
                            .OrderBy(p => p.CreatedAt)
                            .ThenBy(p => p.Id)
                            .Select(p => p.LikeCount)
                            .FirstOrDefault()
                    })
                    .ToDictionaryAsync(
                        x => x.TopicId,
                        x => x.LikeCount,
                        cancellationToken);

                // ====================================================
                // GÁN DỮ LIỆU HIỂN THỊ
                //
                // Đây chỉ là dữ liệu phục vụ View.
                // Không SaveChanges.
                // ====================================================

                foreach (var topic in topics)
                {
                    topic.ReplyCount =
                        replyCounts.TryGetValue(
                            topic.Id,
                            out var replyCount)
                            ? replyCount
                            : 0;

                    topic.LikeCount =
                        firstPostLikes.TryGetValue(
                            topic.Id,
                            out var likeCount)
                            ? likeCount
                            : 0;
                }
            }

            // ========================================================
            // DỮ LIỆU CHO VIEW
            // ========================================================

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;
            ViewBag.PageSize = pageSize;

            ViewBag.Keyword = keyword;
            ViewBag.IsDeleted = isDeleted;
            ViewBag.IsLocked = isLocked;
            ViewBag.IsPinned = isPinned;

            return View(topics);
        }

        // ============================================================
        // CHI TIẾT CHỦ ĐỀ
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Topics.View")]
        public async Task<IActionResult> Details(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var topic = await _context.ForumTopics
                .AsNoTracking()

                .Include(t => t.User)

                .Include(t => t.Book)

                .Include(t =>
                    t.Posts
                        .Where(p => !p.IsDeleted)
                        .OrderBy(p => p.CreatedAt)
                        .ThenBy(p => p.Id))
                    .ThenInclude(p => p.User)

                .FirstOrDefaultAsync(
                    t => t.Id == id,
                    cancellationToken);

            if (topic == null)
            {
                return NotFound();
            }

            // ========================================================
            // TÍNH SỐ BÌNH LUẬN THỰC TẾ
            //
            // Không sử dụng ReplyCount cũ.
            // ========================================================

            topic.ReplyCount = topic.Posts
                .Count(p =>
                    !p.IsDeleted &&
                    !p.IsTopicStarter);

            // ========================================================
            // XÁC ĐỊNH BÀI MỞ ĐẦU
            // ========================================================

            var firstPost = topic.Posts
                .Where(p => p.IsTopicStarter)
                .OrderBy(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .FirstOrDefault();

            // Dữ liệu cũ chưa đánh dấu IsTopicStarter
            // thì lấy bài đầu tiên làm phương án dự phòng.

            if (firstPost == null)
            {
                firstPost = topic.Posts
                    .OrderBy(p => p.CreatedAt)
                    .ThenBy(p => p.Id)
                    .FirstOrDefault();
            }

            topic.LikeCount = firstPost?.LikeCount ?? 0;

            return View(topic);
        }

        // ============================================================
        // GHIM / BỎ GHIM
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Topics.Pin")]
        public async Task<IActionResult> TogglePin(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã chủ đề không hợp lệ."
                });
            }

            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(
                    t => t.Id == id,
                    cancellationToken);

            if (topic == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy chủ đề."
                });
            }

            if (topic.IsDeleted)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Không thể ghim chủ đề đã bị xóa."
                });
            }

            var oldValues = new
            {
                topic.IsPinned,
                topic.UpdatedAt
            };

            topic.IsPinned = !topic.IsPinned;
            topic.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(
                cancellationToken);

            await LogForumTopicActivityAsync(
                "TogglePin",
                topic.IsPinned ? "Ghim chủ đề diễn đàn." : "Bỏ ghim chủ đề diễn đàn.",
                "ForumTopic",
                topic.Id,
                topic.Title,
                oldValues,
                new
                {
                    topic.IsPinned,
                    topic.UpdatedAt
                });

            return Json(new
            {
                success = true,
                isPinned = topic.IsPinned,
                message = topic.IsPinned
                    ? "Đã ghim chủ đề."
                    : "Đã bỏ ghim chủ đề."
            });
        }

        // ============================================================
        // KHÓA / MỞ KHÓA
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Topics.Lock")]
        public async Task<IActionResult> ToggleLock(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã chủ đề không hợp lệ."
                });
            }

            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(
                    t => t.Id == id,
                    cancellationToken);

            if (topic == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy chủ đề."
                });
            }

            if (topic.IsDeleted)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Không thể thay đổi trạng thái chủ đề đã bị xóa."
                });
            }

            var oldValues = new
            {
                topic.IsLocked,
                topic.UpdatedAt
            };

            topic.IsLocked = !topic.IsLocked;
            topic.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(
                cancellationToken);

            await LogForumTopicActivityAsync(
                "ToggleLock",
                topic.IsLocked ? "Khóa chủ đề diễn đàn." : "Mở khóa chủ đề diễn đàn.",
                "ForumTopic",
                topic.Id,
                topic.Title,
                oldValues,
                new
                {
                    topic.IsLocked,
                    topic.UpdatedAt
                });

            return Json(new
            {
                success = true,
                isLocked = topic.IsLocked,
                message = topic.IsLocked
                    ? "Đã khóa chủ đề."
                    : "Đã mở khóa chủ đề."
            });
        }

        // ============================================================
        // XÓA MỀM CHỦ ĐỀ
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Topics.Delete")]
        public async Task<IActionResult> SoftDelete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã chủ đề không hợp lệ."
                });
            }

            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(
                    t => t.Id == id,
                    cancellationToken);

            if (topic == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy chủ đề."
                });
            }

            if (!topic.IsDeleted)
            {
                var oldValues = new
                {
                    topic.IsDeleted,
                    topic.IsPinned,
                    topic.UpdatedAt
                };

                topic.IsDeleted = true;

                // Chủ đề đã xóa không nên tiếp tục được ghim.
                topic.IsPinned = false;

                topic.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogForumTopicActivityAsync(
                    "Delete",
                    "Xóa mềm chủ đề diễn đàn.",
                    "ForumTopic",
                    topic.Id,
                    topic.Title,
                    oldValues,
                    new
                    {
                        topic.IsDeleted,
                        topic.IsPinned,
                        topic.UpdatedAt
                    });
            }

            return Json(new
            {
                success = true,
                isDeleted = true,
                message = "Đã xóa chủ đề."
            });
        }

        // ============================================================
        // KHÔI PHỤC CHỦ ĐỀ
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Topics.Restore")]
        public async Task<IActionResult> Restore(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã chủ đề không hợp lệ."
                });
            }

            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(
                    t => t.Id == id,
                    cancellationToken);

            if (topic == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy chủ đề."
                });
            }

            if (topic.IsDeleted)
            {
                var oldValues = new
                {
                    topic.IsDeleted,
                    topic.UpdatedAt
                };

                topic.IsDeleted = false;
                topic.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogForumTopicActivityAsync(
                    "Restore",
                    "Khôi phục chủ đề diễn đàn.",
                    "ForumTopic",
                    topic.Id,
                    topic.Title,
                    oldValues,
                    new
                    {
                        topic.IsDeleted,
                        topic.UpdatedAt
                    });
            }

            return Json(new
            {
                success = true,
                isDeleted = false,
                message = "Đã khôi phục chủ đề."
            });
        }

        // ============================================================
        // XÓA VĨNH VIỄN CHỦ ĐỀ
        //
        // KHÔNG xóa trực tiếp toàn bộ cây ForumPost.
        // ForumPost còn có:
        // - Replies
        // - Reactions
        // - Reports
        //
        // Việc xóa cứng có thể gây lỗi khóa ngoại và làm mất lịch sử
        // kiểm duyệt.
        //
        // Trong hệ thống quản trị sản xuất:
        // => dùng Xóa mềm là chính.
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Topics.PermanentDelete")]
        public async Task<IActionResult> PermanentDelete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã chủ đề không hợp lệ."
                });
            }

            var topic = await _context.ForumTopics
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    t => t.Id == id,
                    cancellationToken);

            if (topic == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy chủ đề."
                });
            }

            return BadRequest(new
            {
                success = false,
                message =
                    "Chức năng xóa vĩnh viễn chủ đề đang được khóa để bảo toàn lịch sử bài viết và báo cáo vi phạm. Hãy sử dụng Xóa chủ đề."
            });
        }

        // ============================================================
        // XÓA MỀM 1 BÀI VIẾT / BÌNH LUẬN
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Posts.Delete")]
        public async Task<IActionResult> DeletePost(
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
            //
            // Không cập nhật ReplyCount thủ công.
            // Danh sách/chi tiết sẽ tính lại từ ForumPosts.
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

            await _context.SaveChangesAsync(
                cancellationToken);

            await LogForumTopicActivityAsync(
                "DeletePost",
                "Xóa mềm bài viết/bình luận trong diễn đàn.",
                "ForumPost",
                post.Id,
                $"Bài viết thuộc chủ đề {post.TopicId}",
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
        // XÓA NHIỀU CHỦ ĐỀ
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Topics.Delete")]
        public async Task<IActionResult> BulkDelete(
            List<string>? ids,
            CancellationToken cancellationToken = default)
        {
            if (ids == null || ids.Count == 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Chưa chọn chủ đề nào."
                });
            }

            // ========================================================
            // LOẠI ID RỖNG VÀ TRÙNG
            // ========================================================

            ids = ids
                .Where(id =>
                    !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (ids.Count == 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Danh sách chủ đề không hợp lệ."
                });
            }

            // ========================================================
            // LẤY CHỦ ĐỀ
            // ========================================================

            var topics = await _context.ForumTopics
                .Where(t => ids.Contains(t.Id))
                .ToListAsync(cancellationToken);

            if (topics.Count == 0)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy chủ đề cần xóa."
                });
            }

            // ========================================================
            // XÓA MỀM
            // ========================================================

            var affectedCount = 0;
            var changedTopics = new List<object>();
            var oldTopicStates = new List<object>();
            var changedTopicIds = new List<string>();

            foreach (var topic in topics)
            {
                if (topic.IsDeleted)
                {
                    continue;
                }

                oldTopicStates.Add(new
                {
                    topic.Id,
                    topic.Title,
                    topic.IsDeleted,
                    topic.IsPinned,
                    topic.UpdatedAt
                });

                topic.IsDeleted = true;
                topic.IsPinned = false;
                topic.UpdatedAt = DateTime.UtcNow;

                changedTopicIds.Add(topic.Id);

                changedTopics.Add(new
                {
                    topic.Id,
                    topic.Title,
                    topic.IsDeleted,
                    topic.IsPinned,
                    topic.UpdatedAt
                });

                affectedCount++;
            }

            if (affectedCount > 0)
            {
                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogForumTopicActivityAsync(
                    "BulkDelete",
                    $"Xóa mềm hàng loạt {affectedCount} chủ đề diễn đàn.",
                    "ForumTopic",
                    string.Join(",", changedTopicIds),
                    $"Danh sách {affectedCount} chủ đề",
                    oldTopicStates,
                    changedTopics);
            }

            return Json(new
            {
                success = true,
                affectedCount,
                message =
                    affectedCount > 0
                        ? $"Đã xóa {affectedCount} chủ đề."
                        : "Không có chủ đề nào cần xóa."
            });
        }
    }
}