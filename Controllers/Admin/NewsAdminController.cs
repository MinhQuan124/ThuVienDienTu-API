using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Models.DTOs.News;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Services.News;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/admin/news")]
    public class NewsAdminController : StaffBaseController
    {
        private readonly INewsService _newsService;
        private readonly AppDbContext _db;
        private readonly ILogger<NewsAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        public NewsAdminController(
            INewsService newsService,
            AppDbContext db,
            ILogger<NewsAdminController> logger,
            IActivityLogService activityLogService)
        {
            _newsService = newsService;
            _db = db;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // Ghi nhật ký riêng để lỗi ActivityLogs không ảnh hưởng nghiệp vụ tin tức.
        private async Task LogNewsActivityAsync(
            string action,
            string articleId,
            string description,
            object? oldValues = null,
            object? newValues = null)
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
                        Module = "News",
                        Description = description,

                        EntityType = "NewsArticle",
                        EntityId = articleId,
                        EntityName = "Bài viết tin tức",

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
                    "Không thể ghi ActivityLogs cho tin tức {ArticleId}, hành động {Action}.",
                    articleId,
                    action);
            }
        }

        // GET: api/admin/news?page=1&pageSize=20
        [HttpGet]
        [Authorize(Policy = "Permission:News.View")]
        public async Task<IActionResult> GetArticles(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? keyword = null,
            [FromQuery] string? categoryId = null,
            [FromQuery] string? status = null)
        {
            if (page < 1)
            {
                return BadRequest(new
                {
                    message = "Số trang phải lớn hơn hoặc bằng 1."
                });
            }

            var result = await _newsService.GetAdminArticlesAsync(
                page,
                pageSize,
                keyword,
                categoryId,
                status);

            return Ok(result);
        }

        // GET: api/admin/news/categories
        [HttpGet("categories")]
        [Authorize(Policy = "Permission:News.View")]
        public async Task<IActionResult> GetCategories()
        {
            var result = await _newsService.GetAdminCategoriesAsync();
            return Ok(result);
        }

        // GET: api/admin/news/{id}
        [HttpGet("{id}")]
        [Authorize(Policy = "Permission:News.View")]
        public async Task<IActionResult> GetArticleById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message = "ID bài viết không hợp lệ."
                });
            }

            var article = await _newsService.GetAdminArticleByIdAsync(id);

            if (article == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy bài viết."
                });
            }

            return Ok(article);
        }

        // POST: api/admin/news
        [HttpPost]
        [Authorize(Policy = "Permission:News.Create")]
        public async Task<IActionResult> Create(
            [FromBody] NewsArticleCreateDto dto)
        {
            var actorUserId = await GetActorUserIdAsync();

            if (actorUserId == null)
            {
                return Unauthorized(new
                {
                    message = "Không xác định được tài khoản đang đăng nhập."
                });
            }

            try
            {
                var article = await _newsService.CreateAsync(
                    dto,
                    actorUserId);

                await LogNewsActivityAsync(
                    action: "Create",
                    articleId: article.Id,
                    description: "Tạo bài viết tin tức.",
                    newValues: new
                    {
                        ArticleId = article.Id,
                        Operation = "Create"
                    });

                return CreatedAtAction(
                    nameof(GetArticleById),
                    new { id = article.Id },
                    article);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi cơ sở dữ liệu khi tạo tin tức.");

                return Conflict(new
                {
                    message = "Không thể lưu bài viết. Có thể dữ liệu bị trùng hoặc không còn hợp lệ."
                });
            }
        }

        // PUT: api/admin/news/{id}
        [HttpPut("{id}")]
        [Authorize(Policy = "Permission:News.Edit")]
        public async Task<IActionResult> Update(
            string id,
            [FromBody] NewsArticleUpdateDto dto)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message = "ID bài viết không hợp lệ."
                });
            }

            var actorUserId = await GetActorUserIdAsync();

            if (actorUserId == null)
            {
                return Unauthorized(new
                {
                    message = "Không xác định được tài khoản đang đăng nhập."
                });
            }

            try
            {
                // Lấy thông tin trước cập nhật để xác định bản ghi cũ.
                var oldArticle = await _newsService.GetAdminArticleByIdAsync(id);

                var article = await _newsService.UpdateAsync(
                    id,
                    dto,
                    actorUserId);

                if (article == null)
                {
                    return NotFound(new
                    {
                        message = "Không tìm thấy bài viết."
                    });
                }

                await LogNewsActivityAsync(
                    action: "Update",
                    articleId: id,
                    description: "Cập nhật bài viết tin tức.",
                    oldValues: oldArticle,
                    newValues: article);

                return Ok(article);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi cơ sở dữ liệu khi cập nhật tin tức {ArticleId}.",
                    id);

                return Conflict(new
                {
                    message = "Không thể cập nhật bài viết. Có thể dữ liệu bị trùng hoặc không còn hợp lệ."
                });
            }
        }

        // DELETE: api/admin/news/{id}
        // Xóa mềm, không xóa dữ liệu vật lý.
        [HttpDelete("{id}")]
        [Authorize(Policy = "Permission:News.Delete")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message = "ID bài viết không hợp lệ."
                });
            }

            var deleted = await _newsService.SoftDeleteAsync(id);

            if (!deleted)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy bài viết."
                });
            }

            await LogNewsActivityAsync(
                action: "Delete",
                articleId: id,
                description: "Chuyển bài viết tin tức sang trạng thái xóa mềm.",
                oldValues: new { ArticleId = id, IsDeleted = false },
                newValues: new { ArticleId = id, IsDeleted = true });

            return Ok(new
            {
                message = "Đã chuyển bài viết vào trạng thái xóa mềm."
            });
        }

        /// <summary>
        /// Lấy ID tài khoản từ claim đã xác thực,
        /// sau đó xác minh tài khoản tồn tại trong database.
        /// Không lấy ID người tạo từ request của client.
        /// </summary>
        private async Task<string?> GetActorUserIdAsync()
        {
            var principal = User;

            var candidateId =
                principal.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? principal.FindFirstValue("sub")
                ?? principal.FindFirstValue("userId")
                ?? principal.FindFirstValue("UserId");

            if (!string.IsNullOrWhiteSpace(candidateId))
            {
                var user = await _db.Users
                    .AsNoTracking()
                    .Where(u => u.Id == candidateId && u.IsActive)
                    .Select(u => u.Id)
                    .FirstOrDefaultAsync();

                if (user != null)
                    return user;
            }

            // Dự phòng khi cookie không chứa claim ID nhưng có email.
            var email =
                principal.FindFirstValue(ClaimTypes.Email)
                ?? principal.FindFirstValue("email");

            if (string.IsNullOrWhiteSpace(email))
                return null;

            return await _db.Users
                .AsNoTracking()
                .Where(u =>
                    u.Email == email &&
                    u.IsActive &&
                    (u.Role == "Admin" || u.Role == "Staff"))
                .Select(u => u.Id)
                .FirstOrDefaultAsync();
        }
    }
}
