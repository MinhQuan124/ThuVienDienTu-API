using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/notifications")]
    public class NotificationController : ControllerBase
    {
        private readonly AppDbContext _context;

        public NotificationController(AppDbContext context)
        {
            _context = context;
        }

        // danh sách notification
        [HttpGet]
        public async Task<IActionResult> GetMyNotifications(
     int page = 1,
     int pageSize = 20)
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            page = page < 1 ? 1 : page;

            pageSize = pageSize switch
            {
                < 1 => 20,
                > 100 => 100,
                _ => pageSize
            };

            var query = _context.Notifications
                .AsNoTracking()
                .Where(x =>
                    x.UserId == userId &&
                    !x.IsDeleted);

            var total =
                await query.CountAsync();

            var data =
                await query
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Id,

                    x.Type,

                    x.Title,

                    x.Content,

                    x.Url,

                    x.IsRead,

                    CreatedAt =
                        x.CreatedAt
                        .ToString("yyyy-MM-ddTHH:mm:ssZ")
                })
                .ToListAsync();

            return Ok(new
            {
                total,
                page,
                pageSize,
                data
            });
        }

        // mark read 1 cái
        [HttpPost("{id}/read")]
        public async Task<IActionResult> MarkRead(string id)
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var notification =
                await _context.Notifications
                .FirstOrDefaultAsync(x =>
                    x.Id == id &&
                    x.UserId == userId &&
                    !x.IsDeleted);

            if (notification == null)
                return NotFound();

            if (!notification.IsRead)
            {
                notification.IsRead = true;
                notification.ReadAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
            }

            return Ok();
        }

        // mark read tất cả
        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            await _context.Notifications
                .Where(x =>
                    x.UserId == userId &&
                    !x.IsRead &&
                    !x.IsDeleted)
                .ExecuteUpdateAsync(setters =>
                    setters
                        .SetProperty(
                            n => n.IsRead,
                            true)
                        .SetProperty(
                            n => n.ReadAt,
                            DateTime.UtcNow)
                );

            return Ok();
        }

        [HttpGet("unread-count")]
        public async Task<IActionResult> GetUnreadCount()
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            var count =
                await _context.Notifications
                .AsNoTracking()
                .CountAsync(x =>
                    x.UserId == userId &&
                    !x.IsRead &&
                    !x.IsDeleted);

            return Ok(new { count });
        }
    }
}