using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class CommentApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly INotificationService _notificationService;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<CommentApiController> _logger;

        public CommentApiController(
            AppDbContext context,
            INotificationService notificationService,
            IActivityLogService activityLogService,
            ILogger<CommentApiController> logger)
        {
            _context = context;
            _notificationService = notificationService;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // ================================
        // GET COMMENTS BY BOOK (INCLUDE REPLIES)
        // ================================
        [HttpGet("book/{bookId}")]
        public async Task<IActionResult> GetComments(string bookId)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var vnTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

            var comments = await _context.Comments
                .Where(c => c.BookId == bookId && c.ParentId == null)
                .Include(c => c.User)
                .Include(c => c.Reactions)
                .Include(c => c.Replies)
                    .ThenInclude(r => r.User)
                .Include(c => c.Replies)
                    .ThenInclude(r => r.Reactions)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            var result = comments.Select(c => new
            {
                c.Id,
                c.Content,

                CreatedAt = TimeZoneInfo.ConvertTimeFromUtc(c.CreatedAt, vnTimeZone),

                UserId = c.UserId,
                UserName = c.User.FullName,

                Avatar = c.User.Avatar != null
                    ? baseUrl + c.User.Avatar
                    : null,

                LikeCount = c.Reactions.Count(r => r.Type == ReactionType.Like),
                DislikeCount = c.Reactions.Count(r => r.Type == ReactionType.Dislike),

                UserReact = c.Reactions
                    .FirstOrDefault(r => r.UserId == userId)?.Type,

                Replies = c.Replies
                    .OrderBy(r => r.CreatedAt)
                    .Select(r => new
                    {
                        r.Id,
                        r.Content,

                        CreatedAt = TimeZoneInfo.ConvertTimeFromUtc(r.CreatedAt, vnTimeZone),

                        UserId = r.UserId,
                        UserName = r.User.FullName,

                        Avatar = r.User.Avatar != null
                            ? baseUrl + r.User.Avatar
                            : null,

                        LikeCount = r.Reactions.Count(x => x.Type == ReactionType.Like),
                        DislikeCount = r.Reactions.Count(x => x.Type == ReactionType.Dislike),

                        UserReact = r.Reactions
                            .FirstOrDefault(rr => rr.UserId == userId)?.Type
                    })
            });

            return Ok(result);
        }


        // ================================
        // ADD COMMENT OR REPLY
        // ================================
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> AddComment([FromBody] CommentCreateDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Content))
                return BadRequest("Nội dung không được để trống");

            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var comment = new Comment
            {
                Content = dto.Content.Trim(),
                BookId = dto.BookId,
                ParentId = dto.ParentId,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Comments.Add(comment);

            /*
            ======================
            NOTIFICATION WHEN REPLY
            ======================
            */
            if (!string.IsNullOrEmpty(dto.ParentId))
            {
                var parent = await _context.Comments
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == dto.ParentId);

                if (parent != null && parent.UserId != userId)
                {
                    var book = await _context.Books
                        .AsNoTracking()
                        .FirstOrDefaultAsync(b => b.Id == dto.BookId);

                    await _notificationService.CreateAsync(
                        parent.UserId,
                        NotificationType.ForumReply,
                        "Có người trả lời bình luận của bạn",
                        "Ai đó đã phản hồi bình luận của bạn",
                        targetId: dto.BookId,
                        url: book != null
                            ? $"/books/{book.Type}/{book.Slug}"
                            : null,
                        groupKey: $"comment-reply-{parent.Id}"
                    );
                }
            }

            // 🔥 SAVE DUY NHẤT 1 LẦN
            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Create",
                description: dto.ParentId == null
                    ? "Tạo bình luận sách"
                    : "Trả lời bình luận sách",
                entityId: comment.Id,
                entityName: $"Bình luận sách {dto.BookId}",
                newValues: new
                {
                    comment.Id,
                    comment.BookId,
                    comment.ParentId,
                    ContentLength = comment.Content?.Length ?? 0
                });

            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == userId);

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                comment.Id,
                comment.Content,
                comment.CreatedAt,

                UserId = userId,
                UserName = user?.FullName,

                Avatar =
                    user?.Avatar != null
                        ? baseUrl + user.Avatar
                        : null,

                LikeCount = 0,
                DislikeCount = 0,
                UserReact = (ReactionType?)null,
                Replies = new List<object>()
            });
        }


        // ================================
        // EDIT COMMENT
        // ================================
        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> EditComment(string id, [FromBody] CommentEditDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Content))
                return BadRequest("Nội dung không được để trống");

            var comment = await _context.Comments.FindAsync(id);
            if (comment == null) return NotFound();

            var oldValues = new
            {
                comment.Id,
                comment.BookId,
                comment.ParentId,
                ContentLength = comment.Content?.Length ?? 0
            };

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (comment.UserId != userId)
                return Unauthorized("Bạn không có quyền chỉnh sửa bình luận này.");

            comment.Content = dto.Content;
            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Update",
                description: "Cập nhật bình luận sách",
                entityId: comment.Id,
                entityName: $"Bình luận sách {comment.BookId}",
                oldValues: oldValues,
                newValues: new
                {
                    comment.Id,
                    comment.BookId,
                    comment.ParentId,
                    ContentLength = comment.Content?.Length ?? 0
                });

            return Ok("Cập nhật thành công");
        }


        // ================================
        // DELETE COMMENT + REPLIES + REACTIONS
        // ================================
        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> DeleteComment(string id)
        {
            var comment = await _context.Comments
                .Include(c => c.Replies)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (comment == null)
                return NotFound();

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (comment.UserId != userId)
                return Unauthorized("Bạn không có quyền xóa bình luận này.");

            var replyIds = comment.Replies.Select(r => r.Id).ToList();
            var oldValues = new
            {
                comment.Id,
                comment.BookId,
                comment.ParentId,
                ReplyCount = replyIds.Count
            };

            var reactions = await _context.CommentReactions
                .Where(r => r.CommentId == id || replyIds.Contains(r.CommentId))
                .ToListAsync();

            _context.CommentReactions.RemoveRange(reactions);

            _context.Comments.RemoveRange(comment.Replies);
            _context.Comments.Remove(comment);

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Delete",
                description: "Xóa bình luận sách cùng các phản hồi và lượt tương tác",
                entityId: comment.Id,
                entityName: $"Bình luận sách {comment.BookId}",
                oldValues: oldValues,
                newValues: new
                {
                    comment.Id,
                    comment.BookId,
                    IsDeleted = true,
                    DeletedReplyCount = replyIds.Count,
                    DeletedReactionCount = reactions.Count
                });

            return Ok("Đã xóa bình luận.");
        }

        // LIKE / DISLIKE COMMENT (RETURN UPDATED COMMENT)
        [HttpPost("react")]
        [Authorize]
        public async Task<IActionResult> React([FromBody] CommentReactDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;


            var comment = await _context.Comments
                .Include(c => c.Reactions)
                .FirstOrDefaultAsync(c => c.Id == dto.CommentId);

            if (comment == null) return NotFound("Bình luận không tồn tại.");

            var existing = comment.Reactions.FirstOrDefault(r => r.UserId == userId);
            var oldReactionType = existing?.Type;
            string? activityAction = null;

            if (existing != null)
            {
                // Nếu gửi null -> hủy react
                if (dto.Type == null)
                {
                    _context.CommentReactions.Remove(existing);
                    activityAction = "Unreact";
                }
                // Nếu cùng loại -> hủy
                else if (existing.Type == dto.Type)
                {
                    _context.CommentReactions.Remove(existing);
                    activityAction = "Unreact";
                }
                // Nếu khác loại -> đổi
                else
                {
                    existing.Type = dto.Type.Value;
                    activityAction = "ChangeReaction";
                }
            }
            else
            {
                // Nếu chưa có và type không null -> thêm mới
                if (dto.Type != null)
                {
                    activityAction = "React";
                    var newReaction = new CommentReaction
                    {
                        UserId = userId,
                        CommentId = dto.CommentId,
                        Type = dto.Type.Value

                    };
                    _context.CommentReactions.Add(newReaction);
                }
            }

            await _context.SaveChangesAsync();

            var likeCount = await _context.CommentReactions
                .CountAsync(r => r.CommentId == dto.CommentId && r.Type == ReactionType.Like);

            var dislikeCount = await _context.CommentReactions
                .CountAsync(r => r.CommentId == dto.CommentId && r.Type == ReactionType.Dislike);

            var userReact = await _context.CommentReactions
     .Where(r => r.CommentId == dto.CommentId && r.UserId == userId)
     .Select(r => (ReactionType?)r.Type)
     .FirstOrDefaultAsync();

            if (activityAction != null)
            {
                await TryLogActivityAsync(
                    action: activityAction,
                    description: "Thay đổi lượt thích hoặc không thích bình luận",
                    entityId: comment.Id,
                    entityName: $"Bình luận sách {comment.BookId}",
                    oldValues: new
                    {
                        CommentId = comment.Id,
                        ReactionType = oldReactionType?.ToString()
                    },
                    newValues: new
                    {
                        CommentId = comment.Id,
                        ReactionType = userReact?.ToString(),
                        LikeCount = likeCount,
                        DislikeCount = dislikeCount
                    });
            }

            return Ok(new
            {
                Id = comment.Id,
                LikeCount = likeCount,
                DislikeCount = dislikeCount,
                UserReact = userReact
            });

        }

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
                    Module = "Comments",
                    Description = description,
                    EntityType = "Comment",
                    EntityId = entityId,
                    EntityName = entityName,
                    OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                    IsSuccess = true
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho CommentApiController. Action: {Action}, EntityId: {EntityId}",
                    action,
                    entityId);
            }
        }

    }
}
