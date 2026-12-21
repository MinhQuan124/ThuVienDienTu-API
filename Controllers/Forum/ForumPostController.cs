using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs.Forum;
using ThuVienDienTuApi.Models.Forum;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using System.Text.Json;

namespace ThuVienDienTuApi.Controllers.Forum
{
    [ApiController]
    [Route("api/forum/posts")]
    public class ForumPostController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<ForumPostController> _logger;

        public ForumPostController(
            AppDbContext context,
            INotificationService notificationService,
            IActivityLogService activityLogService,
            ILogger<ForumPostController> logger)
        {
            _context = context;
            _notificationService = notificationService;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // ================= GET POSTS BY TOPIC =================
        [HttpGet]
        public async Task<IActionResult> GetPosts(
     [FromQuery] string topicId,
     int page = 1,
     int pageSize = 20)
        {
            if (string.IsNullOrEmpty(topicId))
                return BadRequest("topicId is required");

            pageSize = Math.Clamp(pageSize, 1, 100);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var query = _context.ForumPosts
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.TopicId == topicId)
                .Include(p => p.User)
                .OrderBy(p => p.CreatedAt);

            var total = await query.CountAsync();

            var posts = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            // ⭐ Lấy danh sách postId
            var postIds = posts.Select(p => p.Id).ToList();

            var likedPostIds = new HashSet<string>();

            if (userId != null)
            {
                likedPostIds = await _context.ForumPostReactions
                    .Where(r => r.UserId == userId &&
                                r.Type == "Like" &&
                                postIds.Contains(r.PostId))
                    .Select(r => r.PostId)
                    .ToHashSetAsync();
            }

            return Ok(new
            {
                total,
                page,
                pageSize,
                data = posts.Select(p => new
                {
                    p.Id,
                    p.TopicId,
                    p.Content,
                    p.CreatedAt,
                    p.UpdatedAt,
                    p.ParentId,
                    p.LikeCount,

                    IsLiked = likedPostIds.Contains(p.Id),

                    User = new
                    {
                        p.User.Id,
                        p.User.FullName,
                        Avatar = p.User.Avatar != null
                            ? baseUrl + p.User.Avatar
                            : null
                    }
                })
            });
        }

        // ================= CREATE POST =================
        [Authorize]
        [HttpPost]
        public async Task<IActionResult> CreatePost(CreatePostDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.TopicId))
                return BadRequest("TopicId is required");

            if (string.IsNullOrWhiteSpace(dto.Content))
                return BadRequest("Content cannot be empty");

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var topic = await _context.ForumTopics
                .FirstOrDefaultAsync(t => t.Id == dto.TopicId);

            if (topic == null)
                return NotFound("Topic not found");

            if (topic.IsLocked)
                return BadRequest("Topic is locked");

            ForumPost? parent = null;

            // validate parent
            if (!string.IsNullOrEmpty(dto.ParentId))
            {
                parent = await _context.ForumPosts
                    .FirstOrDefaultAsync(p =>
                        p.Id == dto.ParentId &&
                        p.TopicId == dto.TopicId &&
                        !p.IsDeleted);

                if (parent == null)
                    return BadRequest("Invalid parent post");
            }

            var post = new ForumPost
            {
                TopicId = dto.TopicId,
                UserId = userId,
                Content = dto.Content.Trim(),
                ParentId = dto.ParentId,
                CreatedAt = DateTime.UtcNow,
                IsTopicStarter = false
            };

            _context.ForumPosts.Add(post);

            if (!post.IsTopicStarter)
                topic.ReplyCount++;


            // ===== ADD NOTIFICATION HERE =====

            if (parent != null && parent.UserId != userId)
            {
                await _notificationService.CreateAsync(

                    parent.UserId,

                    NotificationType.ForumReply,

                    "Có người trả lời bài viết của bạn",

                    "Ai đó đã trả lời bình luận của bạn",

                    targetId: topic.Id,

                    url: $"/dien-dan/topic/{topic.Id}",

                    groupKey: $"reply-{parent.Id}"
                );
            }

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Create",
                description: "Bạn đọc tạo bài viết diễn đàn.",
                entityId: post.Id,
                entityName: $"Bài viết diễn đàn - {post.Id}",
                newValues: new
                {
                    post.Id,
                    post.TopicId,
                    post.ParentId,
                    ContentLength = post.Content?.Length ?? 0
                });

            var user = await _context.Users.FindAsync(userId);

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                post.Id,
                post.TopicId,
                post.Content,
                post.CreatedAt,
                post.ParentId,
                post.LikeCount,

                User = new
                {
                    user?.Id,
                    user?.FullName,
                    Avatar = user?.Avatar != null
                        ? baseUrl + user.Avatar
                        : null
                }
            });
        }

        // ================= EDIT POST =================
        [Authorize]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdatePost(string id, UpdatePostDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var post = await _context.ForumPosts
                .Include(p => p.Topic)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (post == null || post.IsDeleted)
                return NotFound();

            // ⭐ topic bị khóa
            if (post.Topic.IsLocked)
                return BadRequest("Topic is locked");

            if (post.UserId != userId)
                return Forbid();

            if (string.IsNullOrWhiteSpace(dto.Content))
                return BadRequest("Content cannot be empty");

            var oldValues = new
            {
                post.Id,
                post.TopicId,
                ContentLength = post.Content?.Length ?? 0,
                post.UpdatedAt
            };

            post.Content = dto.Content.Trim();
            post.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Update",
                description: "Bạn đọc chỉnh sửa bài viết diễn đàn.",
                entityId: post.Id,
                entityName: $"Bài viết diễn đàn - {post.Id}",
                oldValues: oldValues,
                newValues: new
                {
                    post.Id,
                    post.TopicId,
                    ContentLength = post.Content?.Length ?? 0,
                    post.UpdatedAt
                });

            return Ok(new
            {
                post.Id,
                post.Content,
                post.UpdatedAt
            });
        }

        // ================= DELETE POST =================
        [Authorize]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeletePost(string id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var post = await _context.ForumPosts
                .Include(p => p.Topic)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (post == null || post.IsDeleted)
                return NotFound();

            // ⭐ topic bị khóa
            if (post.Topic.IsLocked)
                return BadRequest("Topic is locked");

            if (post.UserId != userId)
                return Forbid();

            var oldValues = new
            {
                post.Id,
                post.TopicId,
                post.IsDeleted,
                post.IsTopicStarter
            };

            post.IsDeleted = true;

            if (!post.IsTopicStarter)
            {
                post.Topic.ReplyCount =
                    Math.Max(0, post.Topic.ReplyCount - 1);
            }

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Delete",
                description: "Bạn đọc xóa mềm bài viết diễn đàn.",
                entityId: post.Id,
                entityName: $"Bài viết diễn đàn - {post.Id}",
                oldValues: oldValues,
                newValues: new
                {
                    post.Id,
                    post.TopicId,
                    post.IsDeleted,
                    post.IsTopicStarter
                });

            return Ok();
        }

        // ================= TOGGLE LIKE =================
        [Authorize]
        [HttpPost("toggle-reaction")]
        public async Task<IActionResult> ToggleReaction(ToggleReactionDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var post = await _context.ForumPosts
                .Include(p => p.Topic)
                .FirstOrDefaultAsync(p => p.Id == dto.PostId);

            if (post == null)
                return NotFound("Post not found");

            if (post.Topic.IsLocked)
                return BadRequest("Topic is locked");

            var existing = await _context.ForumPostReactions
                .FirstOrDefaultAsync(x =>
                    x.PostId == dto.PostId &&
                    x.UserId == userId &&
                    x.Type == "Like");

            bool isLiked;

            if (existing != null)
            {
                _context.ForumPostReactions.Remove(existing);

                post.LikeCount =
                    Math.Max(0, post.LikeCount - 1);

                isLiked = false;
            }
            else
            {
                _context.ForumPostReactions.Add(

                    new ForumPostReaction
                    {
                        PostId = dto.PostId,
                        UserId = userId,
                        Type = "Like"
                    });

                post.LikeCount++;

                isLiked = true;

                // ===== ADD NOTIFICATION HERE =====

                if (post.UserId != userId)
                {
                    await _notificationService.CreateAsync(

                        post.UserId,

                        NotificationType.ForumLike,

                        "Bài viết được thích",

                        "Ai đó vừa thích bài viết của bạn",

                        targetId: post.Id,

                        url: $"/dien-dan/topic/{post.TopicId}",

                        groupKey: $"like-{post.Id}"
                    );

                }
            }

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: isLiked ? "Like" : "Unlike",
                description: isLiked
                    ? "Bạn đọc thích bài viết diễn đàn."
                    : "Bạn đọc bỏ thích bài viết diễn đàn.",
                entityId: post.Id,
                entityName: $"Bài viết diễn đàn - {post.Id}",
                newValues: new
                {
                    post.Id,
                    post.TopicId,
                    IsLiked = isLiked,
                    post.LikeCount
                });

            return Ok(new
            {
                likeCount = post.LikeCount,
                isLiked
            });
        }

        // Ghi nhật ký độc lập với nghiệp vụ; lỗi audit không làm hỏng thao tác của bạn đọc.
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
                await _activityLogService.LogAsync(new ActivityLogRequest
                {
                    UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                    UserName = User.Identity?.Name,
                    FullName = User.FindFirstValue("FullName"),
                    UserRole = User.FindFirstValue(ClaimTypes.Role),
                    Action = action,
                    Module = "Forum",
                    Description = description,
                    EntityType = "ForumPost",
                    EntityId = entityId,
                    EntityName = entityName,
                    OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                    IsSuccess = true
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Không thể ghi ActivityLog cho thao tác {Action} trên ForumPost {EntityId}",
                    action, entityId);
            }
        }

    }

}
