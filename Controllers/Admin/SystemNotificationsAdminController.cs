using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Controllers.Admin;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Models.ViewModels.Notifications;

namespace ThuVienDienTuAdmin.Controllers
{
    /// <summary>
    /// Quản lý thông báo hệ thống dành riêng cho Admin.
    ///
    /// Một lần gửi thông báo tạo ra một BatchId duy nhất.
    /// Mỗi người nhận sẽ có một Notification riêng,
    /// nhưng các Notification cùng lần gửi dùng chung BatchId.
    /// </summary>
    public class SystemNotificationsAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<SystemNotificationsAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        // =========================================================
        // CONFIGURATION
        // =========================================================

        private const int MaxRecentNotifications = 50;

        private const int MaxTitleLength = 200;
        private const int MaxContentLength = 1000;
        private const int MaxUrlLength = 1000;

        private const int MinPriority = 0;
        private const int MaxPriority = 2;


        // =========================================================
        // RECIPIENT TYPES
        // =========================================================

        /// <summary>
        /// Bạn đọc.
        /// </summary>
        private const string RecipientReader = "reader";

        /// <summary>
        /// Cán bộ thư viện.
        /// </summary>
        private const string RecipientStaff = "staff";

        /// <summary>
        /// Admin.
        /// </summary>
        private const string RecipientAdmin = "admin";

        /// <summary>
        /// Bạn đọc + Cán bộ.
        /// Không bao gồm Admin.
        /// </summary>
        private const string RecipientAll = "all";

        /// <summary>
        /// Một người cụ thể.
        /// </summary>
        private const string RecipientIndividual = "individual";


        // =========================================================
        // USER ROLES
        // =========================================================

        private const string RoleUser = "User";
        private const string RoleStaff = "Staff";
        private const string RoleAdmin = "Admin";


        // =========================================================
        // USER STATUS
        // =========================================================

        private const string StatusApproved = "Approved";


        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public SystemNotificationsAdminController(
            AppDbContext context,
            ILogger<SystemNotificationsAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }


        // =========================================================
        // INDEX
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:SystemNotifications.View")]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken = default)
        {
            await LoadRecent(cancellationToken);

            return View(new CreateNotificationVm());
        }


        // =========================================================
        // SEND
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SystemNotifications.Send")]
        public async Task<IActionResult> Send(
            CreateNotificationVm vm,
            CancellationToken cancellationToken = default)
        {
            // =====================================================
            // NORMALIZE
            // =====================================================

            vm.RecipientType =
                NormalizeRecipientType(vm.RecipientType);

            vm.Type =
                string.IsNullOrWhiteSpace(vm.Type)
                    ? NotificationType.System
                    : vm.Type.Trim().ToUpperInvariant();

            vm.Title =
                vm.Title?.Trim()
                ?? string.Empty;

            vm.Content =
                vm.Content?.Trim()
                ?? string.Empty;

            vm.Url =
                string.IsNullOrWhiteSpace(vm.Url)
                    ? null
                    : vm.Url.Trim();

            vm.CitizenId =
                string.IsNullOrWhiteSpace(vm.CitizenId)
                    ? null
                    : vm.CitizenId.Trim();

            vm.DedupKey =
                string.IsNullOrWhiteSpace(vm.DedupKey)
                    ? null
                    : vm.DedupKey.Trim();


            // =====================================================
            // VALIDATION
            // =====================================================

            ValidateCreateNotification(vm);


            // -----------------------------------------------------
            // Nếu không gửi cá nhân thì không cần CitizenId
            // -----------------------------------------------------

            if (vm.RecipientType != RecipientIndividual)
            {
                vm.CitizenId = null;
            }


            // =====================================================
            // MODELSTATE
            // =====================================================

            if (!ModelState.IsValid)
            {
                await LoadRecent(cancellationToken);

                return View("Index", vm);
            }


            // =====================================================
            // BUILD RECIPIENT QUERY
            // =====================================================

            var userQuery = _context.Users
                .AsNoTracking()
                .Where(x =>
                    x.Status == StatusApproved &&
                    x.IsActive);


            switch (vm.RecipientType)
            {
                // -------------------------------------------------
                // BẠN ĐỌC
                // -------------------------------------------------

                case RecipientReader:

                    userQuery = userQuery.Where(x =>
                        x.Role == RoleUser);

                    break;


                // -------------------------------------------------
                // CÁN BỘ
                // -------------------------------------------------

                case RecipientStaff:

                    userQuery = userQuery.Where(x =>
                        x.Role == RoleStaff);

                    break;


                // -------------------------------------------------
                // ADMIN
                // -------------------------------------------------

                case RecipientAdmin:

                    userQuery = userQuery.Where(x =>
                        x.Role == RoleAdmin);

                    break;


                // -------------------------------------------------
                // TẤT CẢ BẠN ĐỌC + CÁN BỘ
                // -------------------------------------------------

                case RecipientAll:

                    userQuery = userQuery.Where(x =>
                        x.Role == RoleUser ||
                        x.Role == RoleStaff);

                    break;


                // -------------------------------------------------
                // MỘT NGƯỜI CỤ THỂ
                // -------------------------------------------------

                case RecipientIndividual:

                    userQuery = userQuery.Where(x =>
                        x.CitizenId == vm.CitizenId);

                    break;


                default:

                    TempData["error"] =
                        "Đối tượng nhận không hợp lệ.";

                    return RedirectToAction(nameof(Index));
            }


            // =====================================================
            // GET RECIPIENT IDS
            // =====================================================

            var userIds = await userQuery
                .Select(x => x.Id)
                .ToListAsync(cancellationToken);


            // =====================================================
            // NO RECIPIENT
            // =====================================================

            if (userIds.Count == 0)
            {
                TempData["error"] =
                    vm.RecipientType == RecipientIndividual
                        ? "Không tìm thấy người dùng phù hợp với CCCD đã nhập."
                        : "Không tìm thấy người nhận phù hợp.";

                return RedirectToAction(nameof(Index));
            }


            // =====================================================
            // CREATE BATCH
            // =====================================================

            var batchId = Guid.NewGuid().ToString("N");

            var now = DateTime.UtcNow;


            // =====================================================
            // BUILD NOTIFICATIONS
            // =====================================================

            var notifications = userIds
                .Select(userId => new Notification
                {
                    Id = Guid.NewGuid().ToString(),

                    BatchId = batchId,

                    RecipientType = vm.RecipientType,

                    UserId = userId,

                    Type = vm.Type,

                    Title = vm.Title,

                    Content = vm.Content,

                    Url = vm.Url,

                    Priority = vm.Priority,

                    CreatedAt = now,

                    UpdatedAt = null,

                    IsRead = false,

                    ReadAt = null,

                    IsDeleted = false,

                    DeduplicationKey =
                        BuildDeduplicationKey(
                            vm.DedupKey,
                            batchId,
                            userId)
                })
                .ToList();


            // =====================================================
            // SAVE BATCH
            // =====================================================

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                await _context.Notifications.AddRangeAsync(
                    notifications,
                    cancellationToken);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await transaction.CommitAsync(
                    cancellationToken);

                await LogActivityAsync(
                    action: "Send",
                    description: $"Gửi thông báo hệ thống cho {userIds.Count:N0} người nhận ({GetRecipientTypeText(vm.RecipientType)}).",
                    entityId: batchId,
                    entityName: vm.Title,
                    oldValues: null,
                    newValues: new
                    {
                        BatchId = batchId,
                        vm.RecipientType,
                        RecipientCount = userIds.Count,
                        vm.Type,
                        vm.Title,
                        ContentLength = vm.Content.Length,
                        vm.Url,
                        vm.Priority
                    });

                _logger.LogInformation(
                    "Admin sent notification batch. " +
                    "BatchId: {BatchId}, " +
                    "RecipientType: {RecipientType}, " +
                    "Type: {NotificationType}, " +
                    "RecipientCount: {RecipientCount}, " +
                    "Title: {Title}.",
                    batchId,
                    vm.RecipientType,
                    vm.Type,
                    userIds.Count,
                    vm.Title);


                TempData["success"] =
                    $"Đã gửi thông báo cho {userIds.Count:N0} người.";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);

                _logger.LogError(
                    ex,
                    "Database error while sending notification batch {BatchId}.",
                    batchId);

                TempData["error"] =
                    "Không thể gửi thông báo. Vui lòng thử lại.";
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);

                _logger.LogError(
                    ex,
                    "Unexpected error while sending notification batch {BatchId}.",
                    batchId);

                TempData["error"] =
                    "Đã xảy ra lỗi khi gửi thông báo.";
            }

            return RedirectToAction(nameof(Index));
        }


        // =========================================================
        // DELETE ONE NOTIFICATION
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SystemNotifications.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["error"] =
                    "Mã thông báo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }


            id = id.Trim();


            var notification =
                await _context.Notifications
                    .FirstOrDefaultAsync(
                        x => x.Id == id,
                        cancellationToken);


            if (notification == null)
            {
                TempData["error"] =
                    "Không tìm thấy thông báo.";

                return RedirectToAction(nameof(Index));
            }


            if (notification.IsDeleted)
            {
                TempData["error"] =
                    "Thông báo đã được xóa trước đó.";

                return RedirectToAction(nameof(Index));
            }


            try
            {
                notification.IsDeleted = true;
                notification.UpdatedAt = DateTime.UtcNow;


                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogActivityAsync(
                    action: "Delete",
                    description: "Xóa mềm một thông báo hệ thống.",
                    entityId: notification.Id,
                    entityName: notification.Title,
                    oldValues: new
                    {
                        IsDeleted = false,
                        notification.Title,
                        notification.BatchId,
                        notification.UserId
                    },
                    newValues: new
                    {
                        notification.IsDeleted,
                        notification.UpdatedAt
                    });

                _logger.LogInformation(
                    "Admin soft-deleted notification {NotificationId}.",
                    id);


                TempData["success"] =
                    "Đã xóa thông báo.";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Database error while deleting notification {NotificationId}.",
                    id);

                TempData["error"] =
                    "Không thể xóa thông báo.";
            }


            return RedirectToAction(nameof(Index));
        }


        // =========================================================
        // DETAIL BY BATCH
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:SystemNotifications.View")]
        public async Task<IActionResult> Detail(
            string batchId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(batchId))
            {
                return BadRequest();
            }


            batchId = batchId.Trim();


            var notification =
                await _context.Notifications
                    .AsNoTracking()
                    .Where(x =>
                        x.BatchId == batchId &&
                        !x.IsDeleted)
                    .Select(x => new
                    {
                        x.BatchId,
                        x.RecipientType,
                        x.Type,
                        x.Title,
                        x.Content,
                        x.Url,
                        x.Priority,
                        CreatedAt = x.CreatedAt
                    })
                    .FirstOrDefaultAsync(
                        cancellationToken);


            if (notification == null)
            {
                return NotFound();
            }


            var totalSent =
                await _context.Notifications
                    .AsNoTracking()
                    .CountAsync(
                        x =>
                            x.BatchId == batchId &&
                            !x.IsDeleted,
                        cancellationToken);


            return Json(new
            {
                notification.BatchId,
                notification.RecipientType,
                RecipientTypeText =
                    GetRecipientTypeText(
                        notification.RecipientType),

                notification.Type,

                notification.Title,

                notification.Content,

                notification.Url,

                notification.Priority,

                notification.CreatedAt,

                TotalSent = totalSent
            });
        }


        // =========================================================
        // EDIT NOTIFICATION BATCH
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SystemNotifications.Edit")]
        public async Task<IActionResult> EditNotification(
            string batchId,
            string newTitle,
            string newContent,
            string? newUrl,
            int priority,
            CancellationToken cancellationToken = default)
        {
            batchId =
                batchId?.Trim()
                ?? string.Empty;

            newTitle =
                newTitle?.Trim()
                ?? string.Empty;

            newContent =
                newContent?.Trim()
                ?? string.Empty;

            newUrl =
                string.IsNullOrWhiteSpace(newUrl)
                    ? null
                    : newUrl.Trim();


            // =====================================================
            // VALIDATE
            // =====================================================

            if (string.IsNullOrWhiteSpace(batchId))
            {
                TempData["error"] =
                    "Mã nhóm thông báo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }


            if (string.IsNullOrWhiteSpace(newTitle))
            {
                TempData["error"] =
                    "Tiêu đề mới không được để trống.";

                return RedirectToAction(nameof(Index));
            }


            if (newTitle.Length > MaxTitleLength)
            {
                TempData["error"] =
                    $"Tiêu đề không được vượt quá {MaxTitleLength} ký tự.";

                return RedirectToAction(nameof(Index));
            }


            if (string.IsNullOrWhiteSpace(newContent))
            {
                TempData["error"] =
                    "Nội dung mới không được để trống.";

                return RedirectToAction(nameof(Index));
            }


            if (newContent.Length > MaxContentLength)
            {
                TempData["error"] =
                    $"Nội dung không được vượt quá {MaxContentLength} ký tự.";

                return RedirectToAction(nameof(Index));
            }


            if (!string.IsNullOrWhiteSpace(newUrl) &&
                newUrl.Length > MaxUrlLength)
            {
                TempData["error"] =
                    $"Đường dẫn không được vượt quá {MaxUrlLength} ký tự.";

                return RedirectToAction(nameof(Index));
            }


            if (priority < MinPriority ||
                priority > MaxPriority)
            {
                TempData["error"] =
                    "Mức độ ưu tiên không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }


            // =====================================================
            // LOAD BATCH
            // =====================================================

            var notifications =
                await _context.Notifications
                    .Where(x =>
                        x.BatchId == batchId &&
                        !x.IsDeleted)
                    .ToListAsync(cancellationToken);


            if (notifications.Count == 0)
            {
                TempData["error"] =
                    "Không tìm thấy nhóm thông báo cần chỉnh sửa.";

                return RedirectToAction(nameof(Index));
            }


            // =====================================================
            // UPDATE
            // =====================================================

            var oldValues = new
            {
                BatchId = batchId,
                Title = notifications[0].Title,
                ContentLength = notifications[0].Content?.Length ?? 0,
                notifications[0].Url,
                notifications[0].Priority,
                RecipientCount = notifications.Count
            };

            var now = DateTime.UtcNow;


            foreach (var notification in notifications)
            {
                notification.Title = newTitle;

                notification.Content = newContent;

                notification.Url = newUrl;

                notification.Priority = priority;

                notification.UpdatedAt = now;
            }


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogActivityAsync(
                    action: "Edit",
                    description: $"Cập nhật nội dung nhóm thông báo cho {notifications.Count:N0} người nhận.",
                    entityId: batchId,
                    entityName: newTitle,
                    oldValues: oldValues,
                    newValues: new
                    {
                        BatchId = batchId,
                        Title = newTitle,
                        ContentLength = newContent.Length,
                        Url = newUrl,
                        Priority = priority,
                        RecipientCount = notifications.Count
                    });

                _logger.LogInformation(
                    "Admin edited notification batch {BatchId}. " +
                    "UpdatedCount: {Count}.",
                    batchId,
                    notifications.Count);


                TempData["success"] =
                    $"Đã cập nhật thông báo cho {notifications.Count:N0} người nhận.";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Database error while editing notification batch {BatchId}.",
                    batchId);

                TempData["error"] =
                    "Không thể cập nhật thông báo.";
            }


            return RedirectToAction(nameof(Index));
        }


        // =========================================================
        // DELETE NOTIFICATION BATCH
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SystemNotifications.Delete")]
        public async Task<IActionResult> DeleteGroup(
            string batchId,
            CancellationToken cancellationToken = default)
        {
            batchId =
                batchId?.Trim()
                ?? string.Empty;


            if (string.IsNullOrWhiteSpace(batchId))
            {
                TempData["error"] =
                    "Mã nhóm thông báo không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }


            var notifications =
                await _context.Notifications
                    .Where(x =>
                        x.BatchId == batchId &&
                        !x.IsDeleted)
                    .ToListAsync(cancellationToken);


            if (notifications.Count == 0)
            {
                TempData["error"] =
                    "Không tìm thấy nhóm thông báo cần xóa.";

                return RedirectToAction(nameof(Index));
            }


            var oldValues = new
            {
                BatchId = batchId,
                Title = notifications[0].Title,
                RecipientCount = notifications.Count,
                IsDeleted = false
            };

            var now = DateTime.UtcNow;


            foreach (var notification in notifications)
            {
                notification.IsDeleted = true;

                notification.UpdatedAt = now;
            }


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogActivityAsync(
                    action: "DeleteGroup",
                    description: $"Xóa mềm toàn bộ nhóm thông báo ({notifications.Count:N0} người nhận).",
                    entityId: batchId,
                    entityName: notifications[0].Title,
                    oldValues: oldValues,
                    newValues: new
                    {
                        BatchId = batchId,
                        RecipientCount = notifications.Count,
                        IsDeleted = true,
                        UpdatedAt = now
                    });

                _logger.LogInformation(
                    "Admin deleted notification batch {BatchId}. " +
                    "DeletedCount: {Count}.",
                    batchId,
                    notifications.Count);


                TempData["success"] =
                    $"Đã xóa thông báo cho {notifications.Count:N0} người nhận.";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Database error while deleting notification batch {BatchId}.",
                    batchId);

                TempData["error"] =
                    "Không thể xóa nhóm thông báo.";
            }


            return RedirectToAction(nameof(Index));
        }


        // =========================================================
        // LOAD RECENT NOTIFICATIONS
        // =========================================================

        private async Task LoadRecent(
            CancellationToken cancellationToken = default)
        {
            var list =
                await _context.Notifications
                    .AsNoTracking()
                    .Where(x =>
                        x.Type == NotificationType.System &&
                        !x.IsDeleted)

                    // Một BatchId = một lần gửi thông báo.
                    // Các Notification của cùng một lần gửi
                    // sẽ được gom thành một dòng trên trang Admin.
                    .GroupBy(x => new
                    {
                        x.BatchId,
                        x.RecipientType,
                        x.Type,
                        x.Title,
                        x.Content,
                        x.Url,
                        x.Priority,
                        x.CreatedAt
                    })

                    .Select(g => new NotificationVm
                    {
                        // =================================================
                        // BATCH
                        // =================================================

                        BatchId =
                            g.Key.BatchId,


                        // =================================================
                        // ĐỐI TƯỢNG NHẬN
                        // =================================================

                        RecipientType =
                            g.Key.RecipientType,

                        RecipientTypeText =
                            GetRecipientTypeText(
                                g.Key.RecipientType),


                        // =================================================
                        // THÔNG TIN THÔNG BÁO
                        // =================================================

                        Type =
                            g.Key.Type,

                        Title =
                            g.Key.Title,

                        Content =
                            g.Key.Content,

                        Url =
                            g.Key.Url,

                        Priority =
                            g.Key.Priority,


                        // =================================================
                        // THỜI GIAN
                        // =================================================

                        CreatedAt =
                            g.Key.CreatedAt,


                        // =================================================
                        // SỐ NGƯỜI NHẬN
                        // =================================================

                        TotalSent =
                            g.Count()
                    })

                    .OrderByDescending(x => x.CreatedAt)

                    .Take(MaxRecentNotifications)

                    .ToListAsync(cancellationToken);


            ViewBag.Recent = list;
        }


        // =========================================================
        // VALIDATE CREATE NOTIFICATION
        // =========================================================

        private void ValidateCreateNotification(
            CreateNotificationVm vm)
        {
            // -----------------------------------------------------
            // RecipientType
            // -----------------------------------------------------

            var validRecipientTypes =
                new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase)
                {
                    RecipientReader,
                    RecipientStaff,
                    RecipientAdmin,
                    RecipientAll,
                    RecipientIndividual
                };


            if (!validRecipientTypes.Contains(
                    vm.RecipientType))
            {
                ModelState.AddModelError(
                    nameof(vm.RecipientType),
                    "Đối tượng nhận không hợp lệ.");
            }


            // -----------------------------------------------------
            // Title
            // -----------------------------------------------------

            if (string.IsNullOrWhiteSpace(vm.Title))
            {
                ModelState.AddModelError(
                    nameof(vm.Title),
                    "Vui lòng nhập tiêu đề thông báo.");
            }
            else if (vm.Title.Length > MaxTitleLength)
            {
                ModelState.AddModelError(
                    nameof(vm.Title),
                    $"Tiêu đề không được vượt quá {MaxTitleLength} ký tự.");
            }


            // -----------------------------------------------------
            // Content
            // -----------------------------------------------------

            if (string.IsNullOrWhiteSpace(vm.Content))
            {
                ModelState.AddModelError(
                    nameof(vm.Content),
                    "Vui lòng nhập nội dung thông báo.");
            }
            else if (vm.Content.Length > MaxContentLength)
            {
                ModelState.AddModelError(
                    nameof(vm.Content),
                    $"Nội dung không được vượt quá {MaxContentLength} ký tự.");
            }


            // -----------------------------------------------------
            // URL
            // -----------------------------------------------------

            if (!string.IsNullOrWhiteSpace(vm.Url) &&
                vm.Url.Length > MaxUrlLength)
            {
                ModelState.AddModelError(
                    nameof(vm.Url),
                    $"Đường dẫn không được vượt quá {MaxUrlLength} ký tự.");
            }


            // -----------------------------------------------------
            // Priority
            // -----------------------------------------------------

            if (vm.Priority < MinPriority ||
                vm.Priority > MaxPriority)
            {
                ModelState.AddModelError(
                    nameof(vm.Priority),
                    "Mức độ ưu tiên phải từ 0 đến 2.");
            }


            // -----------------------------------------------------
            // Individual recipient
            // -----------------------------------------------------

            if (vm.RecipientType == RecipientIndividual)
            {
                if (string.IsNullOrWhiteSpace(vm.CitizenId))
                {
                    ModelState.AddModelError(
                        nameof(vm.CitizenId),
                        "Vui lòng nhập CCCD của người nhận.");
                }
                else if (vm.CitizenId.Length > 12)
                {
                    ModelState.AddModelError(
                        nameof(vm.CitizenId),
                        "CCCD không hợp lệ.");
                }
            }
        }


        // =========================================================
        // NORMALIZE RECIPIENT TYPE
        // =========================================================

        private static string NormalizeRecipientType(
            string? recipientType)
        {
            if (string.IsNullOrWhiteSpace(recipientType))
            {
                return RecipientReader;
            }

            return recipientType
                .Trim()
                .ToLowerInvariant();
        }


        // =========================================================
        // RECIPIENT TYPE TEXT
        // =========================================================

        private static string GetRecipientTypeText(
            string recipientType)
        {
            return recipientType switch
            {
                RecipientReader =>
                    "Bạn đọc",

                RecipientStaff =>
                    "Cán bộ",

                RecipientAdmin =>
                    "Admin",

                RecipientAll =>
                    "Bạn đọc + Cán bộ",

                RecipientIndividual =>
                    "Người cụ thể",

                _ =>
                    "Không xác định"
            };
        }


        // =========================================================
        // DEDUPLICATION KEY
        // =========================================================

        private static string? BuildDeduplicationKey(
            string? dedupKey,
            string batchId,
            string userId)
        {
            if (string.IsNullOrWhiteSpace(dedupKey))
            {
                return null;
            }

            return $"{dedupKey.Trim()}-{batchId}-{userId}";
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogActivityAsync(
            string action,
            string description,
            string entityId,
            string? entityName,
            object? oldValues,
            object? newValues)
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
                        Module = "SystemNotifications",
                        Description = description,
                        EntityType = "Notification",
                        EntityId = entityId,
                        EntityName = entityName,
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
                // ActivityLogs không được làm ảnh hưởng nghiệp vụ gửi/quản lý thông báo.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho thao tác {Action}, EntityId {EntityId}.",
                    action,
                    entityId);
            }
        }
    }
}