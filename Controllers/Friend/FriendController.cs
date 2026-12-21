
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Models.Social;

namespace ThuVienDienTuApi.Controllers.Social
{
    [ApiController]
    [Route("api/friends")]
    public class FriendController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly INotificationService _notificationService;

        public FriendController(
            AppDbContext context,
            INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        // =====================================================
        // SEND FRIEND REQUEST
        // =====================================================

        [Authorize]
        [HttpPost("request/{userId}")]
        public async Task<IActionResult> SendRequest(string userId)
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest("Invalid user ID");

            if (myId == userId)
                return BadRequest("Cannot add yourself");

            // Kiểm tra tài khoản nhận lời mời.
            var userExists = await _context.Users
                .AnyAsync(x => x.Id == userId);

            if (!userExists)
                return NotFound("User not found");

            // Kiểm tra đã là bạn bè chưa.
            var alreadyFriend = await _context.Friends
                .AnyAsync(f =>
                    (f.UserId1 == myId && f.UserId2 == userId) ||
                    (f.UserId1 == userId && f.UserId2 == myId));

            if (alreadyFriend)
                return BadRequest("Already friends");

            // Kiểm tra lời mời đang chờ đã được gửi trước đó.
            var pendingRequest = await _context.FriendRequests
                .AnyAsync(x =>
                    x.SenderId == myId &&
                    x.ReceiverId == userId &&
                    x.Status == "Pending");

            if (pendingRequest)
                return BadRequest("Request already sent");

            var request = new FriendRequest
            {
                SenderId = myId,
                ReceiverId = userId
            };

            _context.FriendRequests.Add(request);

            await _context.SaveChangesAsync();

            // Gửi thông báo cho người nhận.
            await _notificationService.CreateAsync(
                userId,
                "friend_request",
                "Lời mời kết bạn",
                "Bạn có một lời mời kết bạn mới",
                targetId: request.Id,
                data: new
                {
                    requestId = request.Id,
                    senderId = myId
                },
                dedupKey: $"friend_request_{myId}_{userId}"
            );

            await _context.SaveChangesAsync();

            return Ok(request.Id);
        }

        // =====================================================
        // ACCEPT FRIEND REQUEST
        // =====================================================

        [Authorize]
        [HttpPost("accept/{requestId}")]
        public async Task<IActionResult> Accept(string requestId)
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(requestId))
                return BadRequest("Invalid request ID");

            var request = await _context.FriendRequests
                .FirstOrDefaultAsync(x => x.Id == requestId);

            if (request == null)
                return NotFound();

            // Chỉ người nhận mới được chấp nhận lời mời.
            if (request.ReceiverId != myId)
                return Forbid();

            if (request.Status != "Pending")
                return BadRequest("Already handled");

            request.Status = "Accepted";
            request.RespondedAt = DateTime.UtcNow;

            // Chuẩn hóa thứ tự ID để tránh tạo trùng A-B và B-A.
            var userId1 = string.Compare(
                request.SenderId,
                request.ReceiverId,
                StringComparison.Ordinal) < 0
                ? request.SenderId
                : request.ReceiverId;

            var userId2 = string.Compare(
                request.SenderId,
                request.ReceiverId,
                StringComparison.Ordinal) < 0
                ? request.ReceiverId
                : request.SenderId;

            // Kiểm tra quan hệ bạn bè đã tồn tại chưa.
            var exists = await _context.Friends
                .AnyAsync(f =>
                    f.UserId1 == userId1 &&
                    f.UserId2 == userId2);

            if (!exists)
            {
                var friend = new Friend
                {
                    UserId1 = userId1,
                    UserId2 = userId2
                };

                _context.Friends.Add(friend);
            }

            // Thông báo cho người gửi lời mời.
            await _notificationService.CreateAsync(
                request.SenderId,
                "friend_accept",
                "Đã chấp nhận kết bạn",
                "Lời mời kết bạn của bạn đã được chấp nhận",
                targetId: request.Id,
                data: new
                {
                    requestId = request.Id,
                    userId = myId
                }
            );

            await _context.SaveChangesAsync();

            return Ok();
        }

        // =====================================================
        // REJECT FRIEND REQUEST
        // =====================================================

        [Authorize]
        [HttpPost("reject/{requestId}")]
        public async Task<IActionResult> Reject(string requestId)
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            var request = await _context.FriendRequests
                .FirstOrDefaultAsync(x => x.Id == requestId);

            if (request == null)
                return NotFound();

            if (request.ReceiverId != myId)
                return Forbid();

            if (request.Status != "Pending")
                return BadRequest("Already handled");

            request.Status = "Rejected";
            request.RespondedAt = DateTime.UtcNow;

            await _notificationService.CreateAsync(
                request.SenderId,
                "friend_reject",
                "Lời mời bị từ chối",
                "Lời mời kết bạn của bạn đã bị từ chối",
                targetId: request.Id,
                data: new
                {
                    requestId = request.Id,
                    userId = myId
                }
            );

            await _context.SaveChangesAsync();

            return Ok();
        }

        // =====================================================
        // GET FRIENDS
        // =====================================================

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetFriends()
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            var friends = await _context.Friends
                .Where(f =>
                    f.UserId1 == myId ||
                    f.UserId2 == myId)
                .Select(f => new
                {
                    User = f.UserId1 == myId
                        ? f.User2
                        : f.User1
                })
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            return Ok(friends.Select(x => new
            {
                Id = x.User.Id,
                FullName = x.User.FullName,
                Avatar = x.User.Avatar != null
                    ? baseUrl + x.User.Avatar
                    : null
            }).ToList());
        }

        // =====================================================
        // GET FRIEND REQUESTS
        // =====================================================

        [Authorize]
        [HttpGet("requests")]
        public async Task<IActionResult> GetRequests()
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            // Lời mời nhận được.
            var incoming = await _context.FriendRequests
                .Where(x =>
                    x.ReceiverId == myId &&
                    x.Status == "Pending")
                .Select(x => new
                {
                    requestId = x.Id,
                    userId = x.Sender.Id,
                    fullName = x.Sender.FullName,
                    avatar = x.Sender.Avatar != null
                        ? baseUrl + x.Sender.Avatar
                        : null,
                    type = "incoming"
                })
                .ToListAsync();

            // Lời mời đã gửi.
            var outgoing = await _context.FriendRequests
                .Where(x =>
                    x.SenderId == myId &&
                    x.Status == "Pending")
                .Select(x => new
                {
                    requestId = x.Id,
                    userId = x.Receiver.Id,
                    fullName = x.Receiver.FullName,
                    avatar = x.Receiver.Avatar != null
                        ? baseUrl + x.Receiver.Avatar
                        : null,
                    type = "outgoing"
                })
                .ToListAsync();

            return Ok(incoming.Concat(outgoing).ToList());
        }

        // =====================================================
        // REMOVE FRIEND
        // =====================================================

        [Authorize]
        [HttpDelete("{userId}")]
        public async Task<IActionResult> RemoveFriend(string userId)
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest("Invalid user ID");

            var friend = await _context.Friends
                .FirstOrDefaultAsync(f =>
                    (f.UserId1 == myId && f.UserId2 == userId) ||
                    (f.UserId1 == userId && f.UserId2 == myId));

            if (friend == null)
                return NotFound();

            _context.Friends.Remove(friend);

            await _context.SaveChangesAsync();

            return Ok();
        }

        // =====================================================
        // SEARCH USERS
        // =====================================================

        [Authorize]
        [HttpGet("search")]
        public async Task<IActionResult> SearchUsers(
            [FromQuery] string? q,
            int page = 1,
            int pageSize = 10)
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(q))
                return Ok(new List<object>());

            q = q.Trim().ToLower();

            // Giới hạn kích thước truy vấn.
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 20);

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var query =
                from u in _context.Users
                where
                    u.Id != myId &&
                    u.Status == "Approved" &&
                    EF.Functions.Like(
                        u.FullName.ToLower(),
                        $"%{q}%")
                select new
                {
                    u.Id,
                    u.FullName,
                    u.Avatar,

                    IsFriend = _context.Friends.Any(f =>
                        (f.UserId1 == myId && f.UserId2 == u.Id) ||
                        (f.UserId1 == u.Id && f.UserId2 == myId)),

                    SentRequest = _context.FriendRequests.Any(fr =>
                        fr.SenderId == myId &&
                        fr.ReceiverId == u.Id &&
                        fr.Status == "Pending"),

                    ReceivedRequest = _context.FriendRequests.Any(fr =>
                        fr.SenderId == u.Id &&
                        fr.ReceiverId == myId &&
                        fr.Status == "Pending")
                };

            var users = await query
                .OrderBy(x => x.FullName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = users.Select(u => new
            {
                u.Id,
                u.FullName,

                Avatar = u.Avatar != null
                    ? baseUrl + u.Avatar
                    : null,

                Relationship =
                    u.IsFriend ? "friend" :
                    u.SentRequest ? "requested" :
                    u.ReceivedRequest ? "pending" :
                    "none"
            });

            return Ok(result);
        }

        // =====================================================
        // CANCEL FRIEND REQUEST
        // =====================================================

        [Authorize]
        [HttpDelete("request/{userId}")]
        public async Task<IActionResult> CancelRequest(string userId)
        {
            var myId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(myId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(userId))
                return BadRequest("Invalid user ID");

            var request = await _context.FriendRequests
                .FirstOrDefaultAsync(x =>
                    x.SenderId == myId &&
                    x.ReceiverId == userId &&
                    x.Status == "Pending");

            if (request == null)
                return NotFound();

            _context.FriendRequests.Remove(request);

            await _context.SaveChangesAsync();

            return Ok();
        }
    }
}
