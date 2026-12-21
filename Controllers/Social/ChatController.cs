using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers.Social
{
    [Authorize]
    [ApiController]
    [Route("api/chat")]
    public class ChatController : ControllerBase
    {
        private readonly AppDbContext _context;

        // =====================================================
        // 🔐 PAGINATION LIMITS - PRODUCTION HARDENING
        // =====================================================
        private const int MinPage = 1;
        private const int MaxPage = 100000;

        private const int MinPageSize = 1;
        private const int MaxPageSize = 100;

        public ChatController(AppDbContext context)
        {
            _context = context;
        }

        // =====================================================
        // 👥 FRIEND LIST
        // =====================================================
        [HttpGet("friends")]
        public async Task<IActionResult> GetFriends()
        {
            var userId = GetUserId();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var friends = await _context.Friends
                .AsNoTracking()
                .Where(f =>
                    f.UserId1 == userId ||
                    f.UserId2 == userId)
                .Select(f => new
                {
                    id =
                        f.UserId1 == userId
                            ? f.User2.Id
                            : f.User1.Id,

                    name =
                        f.UserId1 == userId
                            ? f.User2.FullName
                            : f.User1.FullName,

                    avatar =
                        f.UserId1 == userId
                            ? (
                                f.User2.Avatar != null
                                    ? baseUrl + f.User2.Avatar
                                    : null
                              )
                            : (
                                f.User1.Avatar != null
                                    ? baseUrl + f.User1.Avatar
                                    : null
                              )
                })
                .ToListAsync();

            return Ok(friends);
        }

        // =====================================================
        // 💬 GET MESSAGES
        // =====================================================
        [HttpGet("{friendId}")]
        public async Task<IActionResult> GetMessages(
            string friendId,
            int page = 1,
            int pageSize = 20)
        {
            var userId = GetUserId();

            // =================================================
            // 🔐 VALIDATE FRIEND ID
            // =================================================
            if (string.IsNullOrWhiteSpace(friendId))
            {
                return BadRequest(new
                {
                    message = "FriendId không hợp lệ."
                });
            }

            // =================================================
            // 🔐 HARDEN PAGINATION
            // Không cho client gửi page/pageSize quá lớn
            // =================================================
            page = Math.Clamp(
                page,
                MinPage,
                MaxPage
            );

            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize
            );

            // =================================================
            // 👥 KIỂM TRA QUAN HỆ BẠN BÈ
            // =================================================
            var isFriend = await _context.Friends
                .AsNoTracking()
                .AnyAsync(f =>
                    (f.UserId1 == userId &&
                     f.UserId2 == friendId) ||

                    (f.UserId1 == friendId &&
                     f.UserId2 == userId)
                );

            if (!isFriend)
                return Forbid();

            // =================================================
            // 🇻🇳 TIMEZONE VIỆT NAM
            // =================================================
            var vnTimeZone =
                TimeZoneInfo.FindSystemTimeZoneById(
                    "SE Asia Standard Time"
                );

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            // =================================================
            // 📩 BASE QUERY
            // =================================================
            var query = _context.Messages
                .AsNoTracking()
                .Include(m => m.Sender)
                .Where(m =>
                    (m.SenderId == userId &&
                     m.ReceiverId == friendId) ||

                    (m.SenderId == friendId &&
                     m.ReceiverId == userId)
                );

            // =================================================
            // 📊 TỔNG SỐ TIN NHẮN
            // =================================================
            var total = await query.CountAsync();

            // =================================================
            // 📄 LẤY TIN NHẮN THEO TRANG
            // =================================================
            var messages = await query
                .OrderByDescending(m => m.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new
                {
                    id = m.Id,

                    content = m.Content,

                    senderId = m.SenderId,

                    receiverId = m.ReceiverId,

                    createdAt =
                        TimeZoneInfo.ConvertTimeFromUtc(
                            m.CreatedAt,
                            vnTimeZone
                        ),

                    isRead = m.IsRead,

                    avatar =
                        m.Sender.Avatar != null
                            ? baseUrl + m.Sender.Avatar
                            : null
                })
                .ToListAsync();

            // =================================================
            // 🔄 ĐẢO LẠI ĐỂ FE HIỂN THỊ CŨ -> MỚI
            // =================================================
            messages.Reverse();

            // =================================================
            // 📦 RESPONSE
            // =================================================
            return Ok(new
            {
                data = messages,

                page,

                pageSize,

                total,

                hasMore = total > page * pageSize
            });
        }

        // =====================================================
        // ✅ MARK MESSAGES AS READ
        // =====================================================
        [HttpPost("read/{friendId}")]
        public async Task<IActionResult> MarkAsRead(string friendId)
        {
            var userId = GetUserId();

            // =================================================
            // 🔐 VALIDATE FRIEND ID
            // =================================================
            if (string.IsNullOrWhiteSpace(friendId))
            {
                return BadRequest(new
                {
                    message = "FriendId không hợp lệ."
                });
            }

            var messages = await _context.Messages
                .Where(m =>
                    m.SenderId == friendId &&
                    m.ReceiverId == userId &&
                    !m.IsRead)
                .ToListAsync();

            foreach (var msg in messages)
            {
                msg.IsRead = true;
            }

            await _context.SaveChangesAsync();

            return Ok();
        }

        // =====================================================
        // 🔑 HELPER
        // =====================================================
        private string GetUserId()
        {
            return User
                .FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new UnauthorizedAccessException();
        }
    }
}