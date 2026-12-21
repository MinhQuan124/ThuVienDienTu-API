
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/forum")]
    [Authorize]
    public class AdminForumController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;

        public AdminForumController(
            AppDbContext context,
            IActivityLogService activityLogService)
        {
            _context = context;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogForumActivityAsync(
            string action,
            string description,
            string entityType,
            string entityId)
        {
            await _activityLogService.LogAsync(new ActivityLogRequest
            {
                UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),

                Action = action,
                Module = "Forum",
                Description = description,

                EntityType = entityType,
                EntityId = entityId,

                IsSuccess = true
            });
        }

        // =========================================================
        // SOFT DELETE POST
        // =========================================================

        [HttpPost("posts/{id}/delete")]
        [Authorize(Policy = "Permission:Forum.Posts.Delete")]
        public async Task<IActionResult> DeletePost(
            string id,
            CancellationToken cancellationToken)
        {
            var post = await _context.ForumPosts
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (post == null)
                return NotFound();

            if (post.IsDeleted)
                return Ok(new { message = "Post already deleted" });

            post.IsDeleted = true;

            await _context.SaveChangesAsync(cancellationToken);

            await LogForumActivityAsync(
                "DeletePost",
                $"Đã xóa mềm bài viết diễn đàn có mã {id}.",
                "ForumPost",
                id);

            return Ok(new { message = "Post deleted" });
        }

        // =========================================================
        // RESTORE POST
        // =========================================================

        [HttpPost("posts/{id}/restore")]
        [Authorize(Policy = "Permission:Forum.Posts.Restore")]
        public async Task<IActionResult> RestorePost(
            string id,
            CancellationToken cancellationToken)
        {
            var post = await _context.ForumPosts
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (post == null)
                return NotFound();

            if (!post.IsDeleted)
                return Ok(new { message = "Post is not deleted" });

            post.IsDeleted = false;

            await _context.SaveChangesAsync(cancellationToken);

            await LogForumActivityAsync(
                "RestorePost",
                $"Đã khôi phục bài viết diễn đàn có mã {id}.",
                "ForumPost",
                id);

            return Ok(new { message = "Post restored" });
        }

        // =========================================================
        // LOCK TOPIC
        // =========================================================

        [HttpPost("topics/{id}/lock")]
        [Authorize(Policy = "Permission:Forum.Topics.Lock")]
        public async Task<IActionResult> LockTopic(
            string id,
            CancellationToken cancellationToken)
        {
            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (topic == null)
                return NotFound();

            if (topic.IsLocked)
                return Ok(new { message = "Topic already locked" });

            topic.IsLocked = true;

            await _context.SaveChangesAsync(cancellationToken);

            await LogForumActivityAsync(
                "LockTopic",
                $"Đã khóa chủ đề diễn đàn có mã {id}.",
                "ForumTopic",
                id);

            return Ok(new { message = "Topic locked" });
        }

        // =========================================================
        // UNLOCK TOPIC
        // =========================================================

        [HttpPost("topics/{id}/unlock")]
        [Authorize(Policy = "Permission:Forum.Topics.Unlock")]
        public async Task<IActionResult> UnlockTopic(
            string id,
            CancellationToken cancellationToken)
        {
            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (topic == null)
                return NotFound();

            if (!topic.IsLocked)
                return Ok(new { message = "Topic already unlocked" });

            topic.IsLocked = false;

            await _context.SaveChangesAsync(cancellationToken);

            await LogForumActivityAsync(
                "UnlockTopic",
                $"Đã mở khóa chủ đề diễn đàn có mã {id}.",
                "ForumTopic",
                id);

            return Ok(new { message = "Topic unlocked" });
        }
    }
}
