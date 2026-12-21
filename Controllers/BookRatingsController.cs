using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.ApiControllers
{
    [ApiController]
    [Authorize(
        AuthenticationSchemes =
            JwtBearerDefaults.AuthenticationScheme)]
    [Route("api/books/{bookId}/ratings")]
    public class BookRatingsController : ControllerBase
    {
        private const int MinPage = 1;
        private const int MaxPage = 100_000;

        private const int MinPageSize = 1;
        private const int MaxPageSize = 100;

        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<BookRatingsController> _logger;

        public BookRatingsController(
            AppDbContext context,
            IActivityLogService activityLogService,
            ILogger<BookRatingsController> logger)
        {
            _context = context;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // =============================
        // RATE / UPDATE BOOK
        // =============================
        [HttpPost]
        public async Task<IActionResult> RateBook(
            string bookId,
            [FromBody] RatingDto dto)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    message = "Book ID không hợp lệ"
                });
            }

            var userId =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            if (dto == null ||
                dto.Rating < 1 ||
                dto.Rating > 5)
            {
                return BadRequest(
                    "Rating phải từ 1-5");
            }

            var book =
                await _context.Books
                    .FirstOrDefaultAsync(
                        b => b.Id == bookId);

            if (book == null)
            {
                return NotFound();
            }

            // Chỉ cần đã từng đọc
            var hasRead =
                await _context.UserBookReads
                    .AnyAsync(x =>
                        x.UserId == userId &&
                        x.BookId == bookId);

            if (!hasRead)
            {
                return BadRequest(new
                {
                    message =
                        "Bạn phải đọc sách này trước khi đánh giá."
                });
            }

            // Lấy cả record đã delete để revive
            var rating =
                await _context.BookRatings
                    .FirstOrDefaultAsync(x =>
                        x.BookId == bookId &&
                        x.UserId == userId);

            var isNewRating = rating == null;
            var oldValues = rating == null ? null : new
            {
                rating.Rating,
                ReviewLength = rating.Review == null ? 0 : rating.Review.Length,
                rating.IsDeleted,
                rating.IsHidden
            };

            if (rating == null)
            {
                rating = new BookRating
                {
                    BookId = bookId,
                    UserId = userId,
                    Rating = dto.Rating,
                    Review = dto.Review,
                    CreatedAt = DateTime.UtcNow,
                    IsDeleted = false,
                    IsHidden = false
                };

                _context.BookRatings.Add(rating);
            }
            else
            {
                // Revive nếu đã xoá
                rating.IsDeleted = false;
                rating.IsHidden = false;

                rating.Rating = dto.Rating;
                rating.Review = dto.Review;
                rating.UpdatedAt = DateTime.UtcNow;
            }

            // Save rating trước
            await _context.SaveChangesAsync();

            // Update statistics
            await UpdateBookRatingStats(book);

            await _context.SaveChangesAsync();

            await TryLogActivityAsync(
                action: isNewRating ? "Create" : "Update",
                description: isNewRating
                    ? "Người dùng tạo đánh giá sách."
                    : "Người dùng cập nhật hoặc khôi phục đánh giá sách.",
                bookId: bookId,
                entityId: rating.Id.ToString(),
                entityName: book.Title,
                oldValues: oldValues,
                newValues: new
                {
                    rating.Rating,
                    ReviewLength = rating.Review == null ? 0 : rating.Review.Length,
                    rating.IsDeleted,
                    rating.IsHidden,
                    book.RatingCount,
                    book.AverageRating
                });

            return Ok(new
            {
                message =
                    "Đánh giá thành công"
            });
        }

        // =============================
        // DELETE RATING
        // =============================
        [HttpDelete]
        public async Task<IActionResult> DeleteRating(
            string bookId)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    message = "Book ID không hợp lệ"
                });
            }

            var userId =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var rating =
                await _context.BookRatings
                    .FirstOrDefaultAsync(x =>
                        x.BookId == bookId &&
                        x.UserId == userId &&
                        !x.IsDeleted);

            if (rating == null)
            {
                return NotFound();
            }

            var oldValues = new
            {
                rating.Rating,
                ReviewLength = rating.Review == null ? 0 : rating.Review.Length,
                rating.IsDeleted,
                rating.IsHidden
            };

            rating.IsDeleted = true;
            rating.UpdatedAt = DateTime.UtcNow;

            var book =
                await _context.Books
                    .FirstOrDefaultAsync(
                        x => x.Id == bookId);

            await _context.SaveChangesAsync();

            if (book != null)
            {
                await UpdateBookRatingStats(book);

                await _context.SaveChangesAsync();
            }

            await TryLogActivityAsync(
                action: "Delete",
                description: "Người dùng xóa đánh giá sách.",
                bookId: bookId,
                entityId: rating.Id.ToString(),
                entityName: book?.Title,
                oldValues: oldValues,
                newValues: new
                {
                    rating.Rating,
                    rating.IsDeleted,
                    rating.IsHidden,
                    RatingCount = book?.RatingCount,
                    AverageRating = book?.AverageRating
                });

            return Ok(new
            {
                message =
                    "Đã xóa đánh giá"
            });
        }

        // =============================
        // GET REVIEWS
        // =============================
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetReviews(
            string bookId,
            int page = 1,
            int pageSize = 10)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    message =
                        "Book ID không hợp lệ"
                });
            }

            /*
            =====================================
            PAGINATION HARD LIMIT
            =====================================

            Không cho client truyền page/pageSize
            quá lớn gây tiêu tốn tài nguyên.

            page:
                1 -> 100000

            pageSize:
                1 -> 100
            =====================================
            */

            page = Math.Clamp(
                page,
                MinPage,
                MaxPage);

            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize);

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            var userId =
                User.FindFirst(
                    ClaimTypes.NameIdentifier)?.Value;

            /*
            =====================================
            BASE QUERY
            =====================================
            */

            var query =
                _context.BookRatings
                    .AsNoTracking()
                    .Where(x =>
                        x.BookId == bookId &&
                        !x.IsDeleted &&
                        !x.IsHidden);

            /*
            =====================================
            TOTAL
            =====================================
            */

            var total =
                await query.CountAsync();

            /*
            =====================================
            REVIEWS
            =====================================
            */

            var reviews =
                await query
                    .OrderByDescending(x =>
                        x.UserId == userId)
                    .ThenByDescending(x =>
                        x.CreatedAt)
                    .Skip(
                        (page - 1) *
                        pageSize)
                    .Take(pageSize)
                    .Select(x => new
                    {
                        x.Id,
                        x.Rating,
                        x.Review,
                        x.CreatedAt,

                        user = new
                        {
                            x.User.Id,
                            x.User.FullName,

                            avatar =
                                x.User.Avatar != null
                                    ? baseUrl +
                                      x.User.Avatar
                                    : null
                        }
                    })
                    .ToListAsync();

            return Ok(new
            {
                total,
                page,
                pageSize,
                reviews
            });
        }

        // =============================
        // RATING SUMMARY
        // =============================
        [HttpGet("summary")]
        [AllowAnonymous]
        public async Task<IActionResult> GetRatingSummary(
            string bookId)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                return BadRequest(new
                {
                    message =
                        "Book ID không hợp lệ"
                });
            }

            var query =
                _context.BookRatings
                    .AsNoTracking()
                    .Where(x =>
                        x.BookId == bookId &&
                        !x.IsDeleted &&
                        !x.IsHidden);

            var total =
                await query.CountAsync();

            if (total == 0)
            {
                return Ok(new
                {
                    average = 0,
                    total = 0
                });
            }

            var stats =
                await query
                    .GroupBy(x => 1)
                    .Select(g => new
                    {
                        average =
                            g.Average(x =>
                                x.Rating),

                        star5 =
                            g.Count(x =>
                                x.Rating == 5),

                        star4 =
                            g.Count(x =>
                                x.Rating == 4),

                        star3 =
                            g.Count(x =>
                                x.Rating == 3),

                        star2 =
                            g.Count(x =>
                                x.Rating == 2),

                        star1 =
                            g.Count(x =>
                                x.Rating == 1)
                    })
                    .FirstOrDefaultAsync();

            return Ok(new
            {
                average =
                    stats?.average ?? 0,

                total,

                stars = new
                {
                    star5 =
                        stats?.star5 ?? 0,

                    star4 =
                        stats?.star4 ?? 0,

                    star3 =
                        stats?.star3 ?? 0,

                    star2 =
                        stats?.star2 ?? 0,

                    star1 =
                        stats?.star1 ?? 0
                }
            });
        }

        private async Task TryLogActivityAsync(
            string action,
            string description,
            string bookId,
            string? entityId = null,
            string? entityName = null,
            object? oldValues = null,
            object? newValues = null)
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
                        Module = "BookRatings",
                        Description = description,
                        EntityType = "BookRating",
                        EntityId = entityId,
                        EntityName = entityName,
                        OldValues = oldValues == null
                            ? null
                            : JsonSerializer.Serialize(oldValues),
                        NewValues = JsonSerializer.Serialize(new
                        {
                            BookId = bookId,
                            Values = newValues
                        }),
                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho đánh giá sách. Action: {Action}, EntityId: {EntityId}",
                    action,
                    entityId);
            }
        }

        // =============================
        // UPDATE BOOK RATING STATS
        // =============================
        private async Task UpdateBookRatingStats(
            Book book)
        {
            var query =
                _context.BookRatings
                    .Where(x =>
                        x.BookId == book.Id &&
                        !x.IsDeleted &&
                        !x.IsHidden);

            book.RatingCount =
                await query.CountAsync();

            book.AverageRating =
                book.RatingCount > 0
                    ? (decimal)
                        await query.AverageAsync(
                            x => x.Rating)
                    : 0;
        }
    }
}