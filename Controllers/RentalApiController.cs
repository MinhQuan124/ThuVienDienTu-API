using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Services;

namespace ThuVienDienTuApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class RentalApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly INotificationService _notificationService;

        private readonly WalletService _walletService;
        private readonly IExpireService _expireService;
        public RentalApiController(
     AppDbContext context,
     INotificationService notificationService,
     WalletService walletService,
     IExpireService expireService) 
        {
            _context = context;
            _notificationService = notificationService;
            _walletService = walletService;
            _expireService = expireService; 
        }

        // =========================================================
        // 🔥 1. Thuê / Gia hạn
        // =========================================================
        [HttpPost("rent")]
        public async Task<IActionResult> RentBook([FromBody] RentBookRequest request)
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var user =
                await _context.Users
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
                return BadRequest("Người dùng không hợp lệ.");

            var book =
                await _context.Books.FindAsync(request.BookId);

            if (book == null)
                return BadRequest("Sách không tồn tại.");

            var plan =
                await _context.RentalPlans
                .FirstOrDefaultAsync(p =>
                    p.Id == request.PlanId &&
                    p.IsActive);

            if (plan == null)
                return BadRequest("Gói thuê không hợp lệ.");

            var now = DateTime.UtcNow;

            var existing =
                await _context.BookRentals
                .FirstOrDefaultAsync(r =>
                    r.UserId == userId &&
                    r.BookId == request.BookId &&
                    r.IsActive &&
                    r.ExpireDate > now);

            var totalDays =
                plan.Days + (plan.BonusDays ?? 0);

            /*
            =========================
            🔁 GIA HẠN
            =========================
            */
            if (existing != null)
            {
                await _walletService.AddTransaction(
                    userId,
                    -plan.Coins,
                    "extend_rental",
                    "Gia hạn thuê sách",
                    existing.Id,
                    "rental"
                );

                var baseDate =
                    existing.ExpireDate > now
                        ? existing.ExpireDate
                        : now;

                existing.ExpireDate =
                    baseDate.AddDays(totalDays);

                existing.CoinsPaid += plan.Coins;

                // 🔥 NOTIFICATION
                await _notificationService.CreateAsync(
                    userId,
                    "rent_extend",
                    "Gia hạn thuê thành công",
                    $"\"{book.Title}\" đã được gia hạn",
                    targetId: existing.Id,
                    url: $"/books/{book.Type}/{book.Slug}",
                    dedupKey: $"rent_extend_{existing.Id}"
                );

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Gia hạn thành công.",
                    expireDate = existing.ExpireDate.ToLocalTime()
                });
            }

            /*
            =========================
            🆕 THUÊ MỚI
            =========================
            */
            if (book.Quantity <= 0)
                return BadRequest("Sách đã hết lượt thuê.");

            var rental = new BookRental
            {
                Id = Guid.NewGuid().ToString(),
                UserId = userId,
                BookId = request.BookId,
                StartDate = now,
                ExpireDate = now.AddDays(totalDays),
                CoinsPaid = plan.Coins,
                IsActive = true
            };

            await _walletService.AddTransaction(
                userId,
                -plan.Coins,
                "rent_book",
                "Thuê sách",
                rental.Id,
                "rental"
            );

            book.Quantity -= 1;

            _context.BookRentals.Add(rental);

            // 🔥 NOTIFICATION
            await _notificationService.CreateAsync(
                userId,
                "rent",
                "Thuê sách thành công",
                $"Bạn đã thuê \"{book.Title}\"",
                targetId: rental.Id,
                url: $"/books/{book.Type}/{book.Slug}",
                dedupKey: $"rent_{rental.Id}"
            );

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Ok(new
            {
                message = "Thuê sách thành công.",
                expireDate = rental.ExpireDate.ToLocalTime()
            });
        }
        // =========================================================
        // 📚 2. Danh sách đang thuê
        // =========================================================
        [HttpGet("my-rentals")]
        public async Task<IActionResult> GetMyRentals()
        {
            await _expireService.HandleExpireAsync(); 

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var now = DateTime.UtcNow;

            var rentals = await _context.BookRentals
                .AsNoTracking()
                .Where(r =>
                    r.UserId == userId &&
                    r.IsActive &&
                    r.ExpireDate > now)
                .Include(r => r.Book)
                .OrderBy(r => r.ExpireDate)
                .Select(r => new
                {
                    rentalId = r.Id,
                    bookId = r.Book.Id,
                    bookTitle = r.Book.Title,
                    type = r.Book.Type,
                    slug = r.Book.Slug,
                    imageUrl =
                        r.Book.Image != null
                            ? baseUrl + r.Book.Image
                            : null,

                    startDate = r.StartDate.ToLocalTime(),
                    expireDate = r.ExpireDate.ToLocalTime(),

                    status = "Active"
                })
                .ToListAsync();

            return Ok(rentals);
        }

        // =========================================================
        // 🕘 3. Lịch sử thuê
        // =========================================================
        [HttpGet("my-rentals-history")]
        public async Task<IActionResult> GetRentalHistory()
        {
            await _expireService.HandleExpireAsync(); 

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var now = DateTime.UtcNow;

            var history = await _context.BookRentals
                .AsNoTracking()
                .Where(r => r.UserId == userId)
                .Include(r => r.Book)
                .OrderByDescending(r => r.StartDate)
                .Select(r => new
                {
                    rentalId = r.Id,
                    bookId = r.Book.Id,
                    bookTitle = r.Book.Title,
                    type = r.Book.Type,
                    slug = r.Book.Slug,

                    imageUrl =
                        r.Book.Image != null
                            ? baseUrl + r.Book.Image
                            : null,

                    startDate = r.StartDate.ToLocalTime(),
                    expireDate = r.ExpireDate.ToLocalTime(),

                    status =
                        r.IsActive && r.ExpireDate > now ? "Active" :
                        !r.IsActive && r.ExpireDate <= now ? "Expired" :
                        "Returned"
                })
                .ToListAsync();

            return Ok(history);
        }
        // =========================================================
        // 🔐 4. Kiểm tra quyền đọc
        // =========================================================
        [HttpGet("check-access/{bookId}")]
        public async Task<IActionResult> CheckAccess(string bookId)
        {
            await _expireService.HandleExpireAsync(); // 🔥 thêm

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var rental = await _context.BookRentals
                .FirstOrDefaultAsync(r =>
                    r.UserId == userId &&
                    r.BookId == bookId &&
                    r.IsActive &&
                    r.ExpireDate > DateTime.UtcNow);

            return Ok(new
            {
                hasAccess = rental != null,
                expireDate = rental?.ExpireDate.ToLocalTime()
            });
        }

        // =========================================================
        // 📤 5. Trả sách
        // =========================================================
        [HttpPost("return/{bookId}")]
        public async Task<IActionResult> ReturnBook(string bookId)
        {
            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            await _expireService.HandleExpireAsync();

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var rental =
                    await _context.BookRentals
                    .Include(x => x.Book)
                    .FirstOrDefaultAsync(r =>
                        r.UserId == userId &&
                        r.BookId == bookId);

                if (rental == null)
                    return BadRequest("Không tìm thấy dữ liệu thuê.");

                if (!rental.IsActive)
                    return BadRequest("Sách đã được trả hoặc đã hết hạn.");

                rental.IsActive = false;

                var reading =
                    await _context.UserBookReads
                    .FirstOrDefaultAsync(x =>
                        x.UserId == userId &&
                        x.BookId == bookId &&
                        x.IsReading);

                if (reading != null)
                {
                    reading.IsReading = false;
                    reading.EndedAt = DateTime.UtcNow;
                    reading.UpdatedAt = DateTime.UtcNow;
                }

                if (rental.Book != null)
                {
                    rental.Book.Quantity += 1;
                }

                // 🔥 NOTIFICATION
                await _notificationService.CreateAsync(
                    userId,
                    "return",
                    "Đã trả sách",
                    $"Bạn đã trả \"{rental.Book?.Title}\"",
                    targetId: rental.Id,
                    url: $"/books/{rental.Book?.Type}/{rental.Book?.Slug}",
                    dedupKey: $"return_rent_{rental.Id}"
                );

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Trả sách thành công."
                });
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
    }

    // =========================================================
    // DTO
    // =========================================================
    public class RentBookRequest
    {
        public string BookId { get; set; }
        public string PlanId { get; set; }
    }
}