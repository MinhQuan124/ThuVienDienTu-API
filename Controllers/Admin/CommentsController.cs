using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/[controller]")]
    public class CommentsController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<CommentsController> _logger;
        private readonly IActivityLogService _activityLogService;

        public CommentsController(
            AppDbContext context,
            ILogger<CommentsController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogCommentActivityAsync(
            string action,
            string description,
            Comment comment,
            CancellationToken cancellationToken = default)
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
                        Module = "Comments",
                        Description = description,

                        EntityType = "Comment",
                        EntityId = comment.Id,
                        EntityName = $"Bình luận sách {comment.BookId}",

                        // Chỉ lưu metadata, không lưu nội dung bình luận
                        // để tránh nhân đôi nội dung người dùng trong nhật ký.
                        NewValues = new
                        {
                            comment.BookId,
                            comment.UserId
                        },

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Không để lỗi ghi nhật ký ảnh hưởng đến việc thêm bình luận.
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký hoạt động {Action} cho bình luận ID {CommentId}",
                    action,
                    comment.Id);
            }
        }

        // =========================================================
        // ADD COMMENT
        // =========================================================

        [HttpPost]
        public async Task<IActionResult> AddComment(
            Comment model,
            CancellationToken cancellationToken = default)
        {
            if (model == null)
            {
                return BadRequest();
            }

            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;

            _context.Comments.Add(model);

            await _context.SaveChangesAsync(cancellationToken);

            // Chỉ ghi nhật ký sau khi lưu bình luận thành công.
            await LogCommentActivityAsync(
                "Create",
                "Thêm bình luận cho tài liệu.",
                model);

            return Ok(model);
        }

        // =========================================================
        // GET COMMENTS BY BOOK
        // =========================================================

        [HttpGet("book/{bookId}")]
        public async Task<IActionResult> GetComments(
            string bookId,
            CancellationToken cancellationToken = default)
        {
            var comments = await _context.Comments
                .Where(c => c.BookId == bookId)
                .Include(c => c.User)
                .ToListAsync(cancellationToken);

            return Ok(comments);
        }
    }
}
