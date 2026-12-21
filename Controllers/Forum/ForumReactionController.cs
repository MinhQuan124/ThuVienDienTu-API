using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs.Forum;
using ThuVienDienTuApi.Models.Forum;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Controllers.Forum
{
    [ApiController]
    [Route("api/forum/reactions")]
    public class ForumReactionController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;

        public ForumReactionController(
            AppDbContext context,
            INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        // ⭐ Like / Unlike
        [Authorize]
        [HttpPost("toggle")]
        public async Task<IActionResult> Toggle(ToggleReactionDto dto)
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var existing = await _context.ForumPostReactions
                .FirstOrDefaultAsync(r =>
                    r.PostId == dto.PostId &&
                    r.UserId == userId);

            // UNLIKE
            if (existing != null)
            {
                _context.ForumPostReactions.Remove(existing);

                await _context.SaveChangesAsync();

                return Ok(new { liked = false });
            }

            // LIKE
            var reaction = new ForumPostReaction
            {
                PostId = dto.PostId,
                UserId = userId
            };

            _context.ForumPostReactions.Add(reaction);

            // 🔥 LẤY POST TRƯỚC (cùng transaction)
            var post = await _context.ForumPosts
                .FirstOrDefaultAsync(x => x.Id == dto.PostId);

            // 🔥 ADD NOTIFICATION (chưa save)
            if (post != null && post.UserId != userId)
            {
                await _notificationService.CreateAsync(
                    post.UserId,
                    NotificationType.ForumLike,
                    "Bài viết được thích",
                    "Ai đó vừa thích bài viết của bạn",
                    targetId: post.Id,
                    url: $"/dien-dan/topic/{post.TopicId}",
                    groupKey: $"post-like-{post.Id}"
                );
            }

            // 🔥 SAVE DUY NHẤT 1 LẦN
            await _context.SaveChangesAsync();

            return Ok(new { liked = true });
        }
    }
}