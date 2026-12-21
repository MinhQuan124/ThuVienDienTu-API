using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Services;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Quản lý bạn đọc trong khu vực quản trị.
    ///
    /// Quyền truy cập:
    /// - Admin
    /// - Staff
    ///
    /// Chức năng:
    /// - Danh sách bạn đọc
    /// - Tìm kiếm
    /// - Lọc trạng thái
    /// - Lọc theo ngày đăng ký
    /// - Xem chi tiết
    /// - Khóa / mở khóa
    /// - Reset mật khẩu
    /// - Vô hiệu hóa tài khoản
    /// - Khôi phục tài khoản
    ///
    /// Lưu ý:
    /// - Không cho xóa cứng bạn đọc tùy tiện.
    /// - Dữ liệu bạn đọc có nhiều quan hệ nghiệp vụ:
    ///   ví, giao dịch, mượn sách, thuê sách, bình luận,
    ///   bạn bè, tin nhắn, membership...
    /// - Sử dụng soft delete bằng Status = "Deleted".
    /// </summary>
    public class UsersController : StaffBaseController
    {
        private readonly AppDbContext _db;
        private readonly INotificationService _notificationService;
        private readonly ILogger<UsersController> _logger;
        private readonly IActivityLogService _activityLogService;

        private const string UserRole = "User";

        private const string StatusApproved = "Approved";
        private const string StatusLocked = "Locked";
        private const string StatusDeleted = "Deleted";

        public UsersController(
            AppDbContext db,
            INotificationService notificationService,
            ILogger<UsersController> logger,
            IActivityLogService activityLogService)
        {
            _db = db;
            _notificationService = notificationService;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // ============================================================
        // DANH SÁCH BẠN ĐỌC
        // URL: /Users
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Users.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            const int pageSize = 15;

            try
            {
                keyword = string.IsNullOrWhiteSpace(keyword)
                    ? null
                    : keyword.Trim();

                status = string.IsNullOrWhiteSpace(status)
                    ? null
                    : status.Trim();

                page = Math.Max(1, page);

                // Thống kê tổng quan toàn bộ bạn đọc, không phụ thuộc bộ lọc.
                var allUsers = _db.Users
                    .AsNoTracking()
                    .Where(u => u.Role == UserRole);

                ViewBag.TotalAll = await allUsers.CountAsync(cancellationToken);
                // Tương thích dữ liệu cũ: Pending là tài khoản đã đăng ký
                // trước khi bỏ cơ chế duyệt, hiện vẫn được tính là đang hoạt động.
                ViewBag.ApprovedCount = await allUsers.CountAsync(
                    u => u.Status == StatusApproved || u.Status == "Pending",
                    cancellationToken);
                ViewBag.LockedCount = await allUsers.CountAsync(
                    u => u.Status == StatusLocked, cancellationToken);
                ViewBag.DeletedCount = await allUsers.CountAsync(
                    u => u.Status == StatusDeleted, cancellationToken);

                var query = allUsers.AsQueryable();

                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    query = query.Where(u =>
                        (u.PhoneNumber != null && u.PhoneNumber.Contains(keyword)) ||
                        (u.FullName != null && u.FullName.Contains(keyword)) ||
                        (u.Email != null && u.Email.Contains(keyword)));
                }

                if (!string.IsNullOrWhiteSpace(status))
                {
                    query = query.Where(u => u.Status == status);
                }

                if (fromDate.HasValue)
                {
                    var startDate = fromDate.Value.Date;
                    query = query.Where(u => u.CreatedAt >= startDate);
                }

                if (toDate.HasValue)
                {
                    // Bao gồm toàn bộ ngày được chọn.
                    var endDate = toDate.Value.Date.AddDays(1);
                    query = query.Where(u => u.CreatedAt < endDate);
                }

                var totalCount = await query.CountAsync(cancellationToken);
                var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

                if (page > totalPages)
                    page = totalPages;

                var users = await query
                    .OrderByDescending(u => u.CreatedAt)
                    .ThenBy(u => u.FullName)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync(cancellationToken);

                ViewBag.Keyword = keyword;
                ViewBag.Status = status;
                ViewBag.FromDate = fromDate;
                ViewBag.ToDate = toDate;
                ViewBag.TotalCount = totalCount;
                ViewBag.CurrentPage = page;
                ViewBag.TotalPages = totalPages;
                ViewBag.PageSize = pageSize;

                return View(users);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải danh sách bạn đọc.");

                TempData["Error"] =
                    "Không thể tải danh sách bạn đọc. Vui lòng thử lại.";

                ViewBag.TotalAll = 0;
                ViewBag.ApprovedCount = 0;
                ViewBag.LockedCount = 0;
                ViewBag.DeletedCount = 0;
                ViewBag.TotalCount = 0;
                ViewBag.CurrentPage = 1;
                ViewBag.TotalPages = 1;
                ViewBag.Keyword = keyword;
                ViewBag.Status = status;
                ViewBag.FromDate = fromDate;
                ViewBag.ToDate = toDate;

                return View(new List<User>());
            }
        }

        // ============================================================
        // CHI TIẾT BẠN ĐỌC
        // URL: /Users/Details/{id}
        // ============================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Users.View")]
        public async Task<IActionResult> Details(
      string id,
      CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            try
            {
                var user = await _db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        u => u.Id == id && u.Role == UserRole,
                        cancellationToken);

                if (user == null)
                    return NotFound();

                // Lấy lịch sử đọc sách của bạn đọc.
                // Chỉ đọc dữ liệu, không cập nhật UserBookRead.
                var readingRecords = await _db.UserBookReads
                    .AsNoTracking()
                    .Where(r => r.UserId == id)
                    .OrderByDescending(r => r.UpdatedAt)
                    .Select(r => new
                    {
                        r.Id,
                        r.BookId,
                        BookTitle = r.Book != null
                            ? r.Book.Title
                            : "Tài liệu không còn tồn tại",
                        BookImage = r.Book != null
                            ? r.Book.Image
                            : null,
                        TotalPages = r.Book != null
                            ? r.Book.TotalPages
                            : null,
                        r.LastPage,
                        r.ScrollOffset,
                        r.IsReading,
                        r.IsFinished,
                        r.ReadingFormat,
                        r.StartedAt,
                        r.UpdatedAt,
                        r.EndedAt
                    })
                    .ToListAsync(cancellationToken);

                // Thống kê theo số đầu sách có bản ghi UserBookRead.
                // Không gọi đây là số phiên đọc độc lập.
                ViewBag.ReadingRecords = readingRecords;
                ViewBag.TotalReadBooks = readingRecords.Count;
                ViewBag.CurrentlyReadingCount =
                    readingRecords.Count(r => r.IsReading && !r.EndedAt.HasValue);

                ViewBag.EndedReadingCount =
                    readingRecords.Count(r => !r.IsReading && r.EndedAt.HasValue);

                return View(user);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi xem chi tiết bạn đọc {UserId}.",
                    id);

                TempData["Error"] =
                    "Không thể tải thông tin bạn đọc.";

                return RedirectToAction(nameof(Index));
            }
        }

        // ============================================================
        // KHÓA / MỞ KHÓA BẠN ĐỌC
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Users.Lock")]
        public async Task<IActionResult> ToggleLock(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            try
            {
                var user = await _db.Users
                    .FirstOrDefaultAsync(
                        u =>
                            u.Id == id &&
                            u.Role == UserRole,
                        cancellationToken);

                if (user == null)
                {
                    return NotFound();
                }

                // Không cho thao tác với tài khoản đã xóa.
                if (user.Status == StatusDeleted)
                {
                    TempData["Error"] =
                        "Tài khoản đã bị vô hiệu hóa.";

                    return RedirectToAction(nameof(Index));
                }

                var oldValues = new
                {
                    user.Status,
                    user.IsActive
                };

                var isLocking =
                    user.Status != StatusLocked;

                if (isLocking)
                {
                    user.Status = StatusLocked;
                    user.IsActive = false;
                }
                else
                {
                    user.Status = StatusApproved;
                    user.IsActive = true;
                }

                user.UpdatedAt =
                    DateTime.UtcNow;

                user.UpdatedBy =
                    User.Identity?.Name ?? "Admin";

                await _db.SaveChangesAsync(
                    cancellationToken);

                await LogUserActivityAsync(
                    isLocking ? "Lock" : "Unlock",
                    user,
                    isLocking ? "Khóa tài khoản bạn đọc." : "Mở khóa tài khoản bạn đọc.",
                    oldValues,
                    new
                    {
                        user.Status,
                        user.IsActive
                    });

                // ====================================================
                // THÔNG BÁO
                // ====================================================

                await _notificationService.CreateAsync(
                    user.Id,
                    NotificationType.System,
                    isLocking
                        ? "Tài khoản đã bị khóa"
                        : "Tài khoản đã được mở khóa",
                    isLocking
                        ? "Tài khoản của bạn đã bị khóa bởi quản trị viên."
                        : "Tài khoản của bạn đã được mở lại.",
                    url: "/",
                    dedupKey:
                        $"user-lock-{user.Id}-{isLocking}",
                    priority: 1);

                TempData["Success"] =
                    isLocking
                        ? "Đã khóa tài khoản bạn đọc."
                        : "Đã mở khóa tài khoản bạn đọc.";

                _logger.LogInformation(
                    "Admin {Action} tài khoản bạn đọc {UserId}.",
                    isLocking ? "khóa" : "mở khóa",
                    user.Id);

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi khóa/mở khóa bạn đọc {UserId}.",
                    id);

                TempData["Error"] =
                    "Không thể cập nhật trạng thái tài khoản.";

                return RedirectToAction(nameof(Index));
            }
        }

        // ============================================================
        // RESET MẬT KHẨU BẠN ĐỌC
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Users.Password.Reset")]
        public async Task<IActionResult> ResetPassword(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            try
            {
                var user = await _db.Users
                    .FirstOrDefaultAsync(
                        u =>
                            u.Id == id &&
                            u.Role == UserRole,
                        cancellationToken);

                if (user == null)
                {
                    return NotFound();
                }

                // Không reset tài khoản đã xóa.
                if (user.Status == StatusDeleted)
                {
                    TempData["Error"] =
                        "Không thể reset mật khẩu tài khoản đã vô hiệu hóa.";

                    return RedirectToAction(
                        nameof(Details),
                        new { id });
                }

                // ====================================================
                // SINH MẬT KHẨU TẠM THỜI
                // ====================================================

                var newPassword =
                    GenerateTemporaryPassword();

                user.PasswordHash =
                    BCrypt.Net.BCrypt.HashPassword(
                        newPassword);

                user.HasPassword = true;

                user.PasswordChangedAt =
                    DateTime.UtcNow;

                user.MustChangePassword = true;

                user.UpdatedAt =
                    DateTime.UtcNow;

                user.UpdatedBy =
                    User.Identity?.Name ?? "Admin";

                await _db.SaveChangesAsync(
                    cancellationToken);

                await LogUserActivityAsync(
                    "ResetPassword",
                    user,
                    "Đặt lại mật khẩu bạn đọc; không ghi mật khẩu tạm thời hoặc hash vào nhật ký.",
                    null,
                    new
                    {
                        PasswordReset = true,
                        user.HasPassword,
                        user.MustChangePassword,
                        user.PasswordChangedAt
                    });

                // ====================================================
                // Không ghi mật khẩu vào log.
                // Chỉ hiển thị một lần cho Admin.
                // ====================================================

                TempData["Success"] =
                    $"Đã reset mật khẩu. Mật khẩu tạm thời: {newPassword}. " +
                    "Bạn đọc sẽ phải đổi mật khẩu khi đăng nhập.";

                _logger.LogInformation(
                    "Admin đã reset mật khẩu bạn đọc {UserId}.",
                    user.Id);

                return RedirectToAction(
                    nameof(Details),
                    new { id });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi reset mật khẩu bạn đọc {UserId}.",
                    id);

                TempData["Error"] =
                    "Không thể reset mật khẩu. Vui lòng thử lại.";

                return RedirectToAction(
                    nameof(Details),
                    new { id });
            }
        }

        // ============================================================
        // VÔ HIỆU HÓA BẠN ĐỌC
        // SOFT DELETE
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Users.Delete")]
        public async Task<IActionResult> SoftDelete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            try
            {
                var user = await _db.Users
                    .FirstOrDefaultAsync(
                        u =>
                            u.Id == id &&
                            u.Role == UserRole,
                        cancellationToken);

                if (user == null)
                {
                    return NotFound();
                }

                if (user.Status == StatusDeleted)
                {
                    TempData["Error"] =
                        "Tài khoản đã được vô hiệu hóa trước đó.";

                    return RedirectToAction(nameof(Index));
                }

                var oldValues = new
                {
                    user.Status,
                    user.IsActive
                };

                user.Status = StatusDeleted;

                user.IsActive = false;

                user.UpdatedAt =
                    DateTime.UtcNow;

                user.UpdatedBy =
                    User.Identity?.Name ?? "Admin";

                await _db.SaveChangesAsync(
                    cancellationToken);

                await LogUserActivityAsync(
                    "SoftDelete",
                    user,
                    "Vô hiệu hóa tài khoản bạn đọc (soft delete).",
                    oldValues,
                    new
                    {
                        user.Status,
                        user.IsActive
                    });

                TempData["Success"] =
                    "Đã vô hiệu hóa tài khoản bạn đọc.";

                _logger.LogInformation(
                    "Admin đã vô hiệu hóa bạn đọc {UserId}.",
                    user.Id);

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi vô hiệu hóa bạn đọc {UserId}.",
                    id);

                TempData["Error"] =
                    "Không thể vô hiệu hóa tài khoản.";

                return RedirectToAction(nameof(Index));
            }
        }

        // ============================================================
        // KHÔI PHỤC BẠN ĐỌC
        //
        // Dùng khi Admin/Staff muốn khôi phục tài khoản
        // đã soft delete.
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Users.Restore")]
        public async Task<IActionResult> Restore(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            try
            {
                var user = await _db.Users
                    .FirstOrDefaultAsync(
                        u =>
                            u.Id == id &&
                            u.Role == UserRole,
                        cancellationToken);

                if (user == null)
                {
                    return NotFound();
                }

                if (user.Status != StatusDeleted)
                {
                    TempData["Error"] =
                        "Tài khoản này không ở trạng thái đã vô hiệu hóa.";

                    return RedirectToAction(nameof(Index));
                }

                var oldValues = new
                {
                    user.Status,
                    user.IsActive
                };

                user.Status = StatusApproved;

                user.IsActive = true;

                user.UpdatedAt =
                    DateTime.UtcNow;

                user.UpdatedBy =
                    User.Identity?.Name ?? "Admin";

                await _db.SaveChangesAsync(
                    cancellationToken);

                await LogUserActivityAsync(
                    "Restore",
                    user,
                    "Khôi phục tài khoản bạn đọc.",
                    oldValues,
                    new
                    {
                        user.Status,
                        user.IsActive
                    });

                await _notificationService.CreateAsync(
                    user.Id,
                    NotificationType.System,
                    "Tài khoản đã được khôi phục",
                    "Tài khoản bạn đọc của bạn đã được quản trị viên khôi phục.",
                    url: "/",
                    dedupKey:
                        $"user-restore-{user.Id}-{DateTime.UtcNow:yyyyMMddHHmm}",
                    priority: 1);

                TempData["Success"] =
                    "Đã khôi phục tài khoản bạn đọc.";

                _logger.LogInformation(
                    "Admin đã khôi phục bạn đọc {UserId}.",
                    user.Id);

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi khôi phục bạn đọc {UserId}.",
                    id);

                TempData["Error"] =
                    "Không thể khôi phục tài khoản.";

                return RedirectToAction(nameof(Index));
            }
        }

        // ============================================================
        // XÓA CỨNG BẠN ĐỌC
        //
        // PRODUCTION:
        // Không xóa cứng trực tiếp vì User có rất nhiều dữ liệu
        // nghiệp vụ liên quan.
        //
        // Thay vào đó yêu cầu Admin/Staff dùng SoftDelete.
        // ============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Users.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var exists = await _db.Users
                .AsNoTracking()
                .AnyAsync(
                    u =>
                        u.Id == id &&
                        u.Role == UserRole,
                    cancellationToken);

            if (!exists)
            {
                return NotFound();
            }

            TempData["Error"] =
                "Không cho phép xóa cứng bạn đọc tại khu vực quản trị. " +
                "Hãy sử dụng chức năng Vô hiệu hóa để bảo toàn lịch sử dữ liệu.";

            _logger.LogWarning(
                "Yêu cầu xóa cứng bạn đọc bị từ chối. UserId={UserId}",
                id);

            return RedirectToAction(nameof(Index));
        }

        // ============================================================
        // ACTIVITY LOG
        // ============================================================

        private async Task LogUserActivityAsync(
            string action,
            User targetUser,
            string description,
            object? oldValues,
            object? newValues)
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
                        Module = "Users",
                        Description = description,
                        EntityType = "User",
                        EntityId = targetUser.Id,
                        EntityName = targetUser.FullName,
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
                // Nhật ký lỗi không được làm ảnh hưởng nghiệp vụ quản lý bạn đọc.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho Users action {Action}, UserId {UserId}.",
                    action,
                    targetUser.Id);
            }
        }

        // ============================================================
        // SINH MẬT KHẨU TẠM THỜI
        // ============================================================

        private static string GenerateTemporaryPassword()
        {
            // 12 ký tự:
            // chữ hoa + chữ thường + số + ký tự đặc biệt

            const string upper =
                "ABCDEFGHJKLMNPQRSTUVWXYZ";

            const string lower =
                "abcdefghijkmnopqrstuvwxyz";

            const string numbers =
                "23456789";

            const string special =
                "@#$%";

            var random =
                Random.Shared;

            var chars = new List<char>
            {
                upper[random.Next(upper.Length)],
                lower[random.Next(lower.Length)],
                numbers[random.Next(numbers.Length)],
                special[random.Next(special.Length)]
            };

            const string all =
                upper + lower + numbers + special;

            while (chars.Count < 12)
            {
                chars.Add(
                    all[random.Next(all.Length)]);
            }

            return new string(
                chars
                    .OrderBy(_ => random.Next())
                    .ToArray());
        }
    }
}