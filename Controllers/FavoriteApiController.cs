using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public class FavoriteApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<FavoriteApiController> _logger;

        public FavoriteApiController(
            AppDbContext context,
            IActivityLogService activityLogService,
            ILogger<FavoriteApiController> logger)
        {
            _context = context;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách sách yêu thích của chính tài khoản đang đăng nhập.
        /// </summary>
        [HttpGet("{userId}")]
        public async Task<IActionResult> GetFavorites(string userId)
        {
            var currentUserId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(currentUserId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest(new
                {
                    message = "UserId không được để trống."
                });

            // Không cho phép người dùng xem danh sách yêu thích của tài khoản khác.
            if (!string.Equals(currentUserId, userId, StringComparison.Ordinal))
                return Forbid();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var favorites = await _context.Favorites
                .AsNoTracking()
                .Where(f => f.UserId == currentUserId)
                .Select(f => new
                {
                    f.BookId,
                    f.Book.Title,
                    f.Book.Type,
                    f.Book.Slug,
                    f.Book.Views,

                    Author = f.Book.Author != null
                        ? f.Book.Author.Name
                        : null,

                    ImageUrl = f.Book.Image != null
                        ? baseUrl + f.Book.Image
                        : null,

                    favoriteCount = _context.Favorites
                        .Count(x => x.BookId == f.BookId)
                })
                .ToListAsync();

            return Ok(favorites);
        }

        /// <summary>
        /// Thêm sách vào danh sách yêu thích của chính tài khoản đang đăng nhập.
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddFavorite(
            [FromBody] FavoriteCreateDto model)
        {
            var currentUserId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(currentUserId))
                return Unauthorized();

            if (model == null || string.IsNullOrWhiteSpace(model.BookId))
            {
                return BadRequest(new
                {
                    message = "BookId không được để trống."
                });
            }

            // Không tin UserId do client gửi lên.
            // Luôn sử dụng UserId lấy từ JWT.
            var bookId = model.BookId.Trim();

            var book = await _context.Books
                .FirstOrDefaultAsync(b => b.Id == bookId);

            if (book == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy sách."
                });
            }

            var exists = await _context.Favorites
                .AnyAsync(f =>
                    f.UserId == currentUserId &&
                    f.BookId == bookId);

            if (exists)
            {
                return BadRequest(new
                {
                    message = "Sách này đã có trong danh sách yêu thích."
                });
            }

            var favorite = new Favorite
            {
                UserId = currentUserId,
                BookId = bookId,
                CreatedAt = DateTime.UtcNow
            };

            _context.Favorites.Add(favorite);

            // Cập nhật số lượt yêu thích của sách.
            book.FavoriteCount++;

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "AddFavorite",
                description: "Người dùng thêm sách vào danh sách yêu thích.",
                entityId: bookId,
                entityName: book.Title,
                newValues: new
                {
                    BookId = bookId,
                    BookTitle = book.Title,
                    FavoriteCount = book.FavoriteCount
                });

            return Ok(new
            {
                message = "Đã thêm vào danh sách yêu thích!"
            });
        }

        /// <summary>
        /// Xóa sách khỏi danh sách yêu thích của chính tài khoản đang đăng nhập.
        /// </summary>
        [HttpDelete("{userId}/{bookId}")]
        public async Task<IActionResult> RemoveFavorite(
            string userId,
            string bookId)
        {
            var currentUserId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(currentUserId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest(new
                {
                    message = "UserId không được để trống."
                });
            }

            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    message = "BookId không được để trống."
                });
            }

            // Không cho phép xóa Favorite của người dùng khác.
            if (!string.Equals(currentUserId, userId, StringComparison.Ordinal))
                return Forbid();

            var favorite = await _context.Favorites
                .FirstOrDefaultAsync(f =>
                    f.UserId == currentUserId &&
                    f.BookId == bookId);

            if (favorite == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy sách trong danh sách yêu thích."
                });
            }

            _context.Favorites.Remove(favorite);

            // Giảm FavoriteCount nhưng không cho phép âm.
            var book = await _context.Books
                .FirstOrDefaultAsync(b => b.Id == bookId);

            var oldFavoriteCount = book?.FavoriteCount;

            if (book != null && book.FavoriteCount > 0)
            {
                book.FavoriteCount--;
            }

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "RemoveFavorite",
                description: "Người dùng xóa sách khỏi danh sách yêu thích.",
                entityId: bookId,
                entityName: book?.Title ?? bookId,
                oldValues: new
                {
                    BookId = bookId,
                    FavoriteCount = oldFavoriteCount
                },
                newValues: new
                {
                    BookId = bookId,
                    FavoriteCount = book?.FavoriteCount
                });

            return Ok(new
            {
                message = "Đã xóa khỏi danh sách yêu thích."
            });
        }

        /// <summary>
        /// Lấy UserId của tài khoản đang đăng nhập từ JWT. 
        /// </summary>
        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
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
                    UserId = GetCurrentUserId(),
                    UserName = User.Identity?.Name,
                    FullName = User.FindFirstValue("FullName"),
                    UserRole = User.FindFirstValue(ClaimTypes.Role),
                    Action = action,
                    Module = "Favorites",
                    Description = description,
                    EntityType = "Favorite",
                    EntityId = entityId,
                    EntityName = entityName,
                    OldValues = oldValues == null
                        ? null
                        : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues == null
                        ? null
                        : JsonSerializer.Serialize(newValues),
                    IsSuccess = true
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // ActivityLogs không được làm ảnh hưởng nghiệp vụ yêu thích sách.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho thao tác {Action}, BookId {BookId}.",
                    action,
                    entityId);
            }
        }
    }
}
