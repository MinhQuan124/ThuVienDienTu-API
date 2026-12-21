
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Models.UserSecurity;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Quản lý tài khoản cán bộ thư viện và tạo tài khoản quản trị viên.
    /// Chỉ Admin được truy cập các chức năng trong controller này.
    /// </summary>
    [Authorize(
        AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme,
        Roles = "Admin")]
    public class AdminStaffController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IActivityLogService _activityLogService;

        public AdminStaffController(
            AppDbContext context,
            IActivityLogService activityLogService)
        {
            _context = context;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // PERMISSION HELPERS
        // =========================================================

        private static bool IsExcludedPermission(Permission permission)
        {
            if (string.IsNullOrWhiteSpace(permission.Code))
                return true;

            var code = permission.Code.Trim();

            return code.StartsWith("Membership.", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("Borrow.", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("Rent.", StringComparison.OrdinalIgnoreCase)
                || code.StartsWith("Staff.", StringComparison.OrdinalIgnoreCase);
        }

        private async Task<List<Permission>> GetActivePermissionsAsync(
            CancellationToken cancellationToken)
        {
            var permissions = await _context.Permissions
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Group)
                .ThenBy(x => x.Name)
                .ToListAsync(cancellationToken);

            return permissions
                .Where(x => !IsExcludedPermission(x))
                .ToList();
        }

        private async Task LoadPermissionsAsync(
            IEnumerable<string>? selectedPermissionIds,
            CancellationToken cancellationToken)
        {
            var permissions = await GetActivePermissionsAsync(cancellationToken);

            var selected = new HashSet<string>(
                selectedPermissionIds ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);

            ViewData["Permissions"] = permissions;
            ViewData["SelectedPermissionIds"] = selected;
        }

        private async Task<List<Permission>> GetValidPermissionsAsync(
            IEnumerable<string>? permissionIds,
            CancellationToken cancellationToken)
        {
            var ids = (permissionIds ?? Enumerable.Empty<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (ids.Count == 0)
                return new List<Permission>();

            var permissions = await _context.Permissions
                .Where(x => x.IsActive && ids.Contains(x.Id))
                .ToListAsync(cancellationToken);

            return permissions
                .Where(x => !IsExcludedPermission(x))
                .ToList();
        }

        // =========================================================
        // CURRENT USER / ACTIVITY LOG
        // =========================================================

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        /// <summary>
        /// Ghi nhật ký thao tác quản lý cán bộ.
        /// Chỉ gọi sau khi thao tác nghiệp vụ đã lưu thành công.
        /// Không ghi mật khẩu, mã băm mật khẩu hoặc CCCD.
        /// </summary>
        private async Task LogStaffActivityAsync(
            string action,
            string description,
            User staff,
            CancellationToken cancellationToken)
        {
            await _activityLogService.LogAsync(new ActivityLogRequest
            {
                UserId = GetCurrentUserId(),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),

                Action = action,
                Module = "Staff",
                Description = description,

                EntityType = "User",
                EntityId = staff.Id,
                EntityName = staff.FullName,

                IsSuccess = true
            });
        }

        /// <summary>
        /// Ghi nhật ký tạo tài khoản quản trị viên.
        /// Không ghi mật khẩu, mã băm mật khẩu hoặc CCCD.
        /// </summary>
        private async Task LogAdminActivityAsync(
            string action,
            string description,
            User admin,
            CancellationToken cancellationToken)
        {
            await _activityLogService.LogAsync(new ActivityLogRequest
            {
                UserId = GetCurrentUserId(),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),

                Action = action,
                Module = "AdminAccounts",
                Description = description,

                EntityType = "User",
                EntityId = admin.Id,
                EntityName = admin.FullName,

                IsSuccess = true
            });
        }

        // =========================================================
        // INDEX
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            string? keyword,
            bool? isActive,
            CancellationToken cancellationToken = default)
        {
            keyword = keyword?.Trim();

            var query = _context.Users
                .AsNoTracking()
                .Where(x => x.Role == "Staff");

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var normalizedKeyword = keyword.ToLower();

                query = query.Where(x =>
                    (x.FullName != null &&
                     x.FullName.ToLower().Contains(normalizedKeyword))
                    ||
                    (x.Email != null &&
                     x.Email.ToLower().Contains(normalizedKeyword))
                    ||
                    (x.PhoneNumber != null &&
                     x.PhoneNumber.Contains(keyword)));
            }

            if (isActive.HasValue)
            {
                query = query.Where(x => x.IsActive == isActive.Value);
            }

            var staffs = await query
                .OrderBy(x => x.FullName)
                .ThenBy(x => x.Email)
                .ToListAsync(cancellationToken);

            ViewData["Keyword"] = keyword;
            ViewData["IsActive"] = isActive;

            return View(staffs);
        }

        // =========================================================
        // ADMINS - DANH SÁCH QUẢN TRỊ VIÊN
        // GET: /AdminStaff/Admins
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Admins(
            string? keyword,
            bool? isActive,
            CancellationToken cancellationToken = default)
        {
            keyword = keyword?.Trim();

            var query = _context.Users
                .AsNoTracking()
                .Where(x => x.Role == "Admin");

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var normalizedKeyword = keyword.ToLower();

                query = query.Where(x =>
                    (x.FullName != null &&
                     x.FullName.ToLower().Contains(normalizedKeyword))
                    ||
                    (x.Email != null &&
                     x.Email.ToLower().Contains(normalizedKeyword))
                    ||
                    (x.PhoneNumber != null &&
                     x.PhoneNumber.Contains(keyword)));
            }

            if (isActive.HasValue)
            {
                query = query.Where(x => x.IsActive == isActive.Value);
            }

            var admins = await query
                .OrderBy(x => x.FullName)
                .ThenBy(x => x.Email)
                .ToListAsync(cancellationToken);

            ViewData["AccountTab"] = "admin";
            ViewData["Keyword"] = keyword;
            ViewData["IsActive"] = isActive;

            return View("Index", admins);
        }

        // =========================================================
        // CREATE - GET
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Create(
            CancellationToken cancellationToken = default)
        {
            await LoadPermissionsAsync(null, cancellationToken);

            return View(new StaffCreateViewModel());
        }

        // =========================================================
        // CREATE - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            StaffCreateViewModel model,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                await LoadPermissionsAsync(
                    model.PermissionIds,
                    cancellationToken);

                return View(model);
            }

            var normalizedEmail = model.Email.Trim().ToLowerInvariant();

            var emailExists = await _context.Users
                .AnyAsync(
                    x => x.Email != null &&
                         x.Email.ToLower() == normalizedEmail,
                    cancellationToken);

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email đã tồn tại trong hệ thống.");

                await LoadPermissionsAsync(
                    model.PermissionIds,
                    cancellationToken);

                return View(model);
            }

            var normalizedCitizenId = model.CitizenId.Trim();

            var citizenIdExists = await _context.Users
                .AnyAsync(
                    x => x.CitizenId == normalizedCitizenId,
                    cancellationToken);

            if (citizenIdExists)
            {
                ModelState.AddModelError(
                    nameof(model.CitizenId),
                    "Số CCCD này đã được sử dụng.");

                await LoadPermissionsAsync(
                    model.PermissionIds,
                    cancellationToken);

                return View(model);
            }

            var currentUserId = GetCurrentUserId();

            var staff = new User
            {
                Id = Guid.NewGuid().ToString(),

                FullName = model.FullName.Trim(),
                Email = normalizedEmail,

                // Users.PhoneNumber là cột NOT NULL.
                PhoneNumber = model.PhoneNumber?.Trim() ?? string.Empty,

                CitizenId = normalizedCitizenId,

                // Không nhận Role từ form.
                Role = "Staff",

                // Cột CitizenIdImage hiện yêu cầu NOT NULL.
                CitizenIdImage = string.Empty,

                IsActive = true,
                HasPassword = true,
                MustChangePassword = true,
                PasswordChangedAt = null,

                PasswordHash =
                    BCrypt.Net.BCrypt.HashPassword(model.Password),

                CreatedAt = DateTime.UtcNow,
                CreatedBy = currentUserId,
                UpdatedAt = null,
                UpdatedBy = null
            };

            var selectedPermissions = await GetValidPermissionsAsync(
                model.PermissionIds,
                cancellationToken);

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                _context.Users.Add(staff);

                foreach (var permission in selectedPermissions)
                {
                    _context.UserPermissions.Add(new UserPermission
                    {
                        UserId = staff.Id,
                        PermissionId = permission.Id,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = currentUserId
                    });
                }

                await _context.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            // Ghi nhật ký sau khi giao dịch tạo tài khoản thành công.
            await LogStaffActivityAsync(
                "Create",
                $"Đã tạo tài khoản cán bộ \"{staff.FullName}\" ({staff.Email}).",
                staff,
                cancellationToken);

            TempData["Success"] =
                $"Đã tạo tài khoản cán bộ \"{staff.FullName}\".";

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // CREATE ADMIN - GET
        // GET: /AdminStaff/CreateAdmin
        // =========================================================

        [HttpGet]
        public IActionResult CreateAdmin()
        {
            return View(new AdminCreateViewModel());
        }

        // =========================================================
        // CREATE ADMIN - POST
        // POST: /AdminStaff/CreateAdmin
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAdmin(
            AdminCreateViewModel model,
            CancellationToken cancellationToken = default)
        {
            // Không nhận Role từ form. Role luôn được gán cứng ở server.
            model.FullName = model.FullName?.Trim() ?? string.Empty;
            model.Email = model.Email?.Trim() ?? string.Empty;
            model.PhoneNumber = model.PhoneNumber?.Trim();

            // CCCD là thông tin tùy chọn đối với tài khoản Admin.
            // Chuẩn hóa chuỗi rỗng thành null để không tạo giá trị CCCD giả.
            model.CitizenId = string.IsNullOrWhiteSpace(model.CitizenId)
                ? null
                : model.CitizenId.Trim();

            if (!ModelState.IsValid)
                return View(model);

            var normalizedEmail = model.Email.ToLowerInvariant();

            var emailExists = await _context.Users
                .AnyAsync(
                    x => x.Email != null &&
                         x.Email.ToLower() == normalizedEmail,
                    cancellationToken);

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email đã tồn tại trong hệ thống.");

                return View(model);
            }

            var normalizedCitizenId = model.CitizenId;

            // Chỉ kiểm tra trùng khi người tạo có nhập CCCD.
            if (!string.IsNullOrWhiteSpace(normalizedCitizenId))
            {
                var citizenIdExists = await _context.Users
                    .AnyAsync(
                        x => x.CitizenId == normalizedCitizenId,
                        cancellationToken);

                if (citizenIdExists)
                {
                    ModelState.AddModelError(
                        nameof(model.CitizenId),
                        "Số CCCD này đã được sử dụng.");

                    return View(model);
                }
            }

            var currentUserId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(currentUserId))
                return Challenge(CookieAuthenticationDefaults.AuthenticationScheme);

            var now = DateTime.UtcNow;

            var admin = new User
            {
                Id = Guid.NewGuid().ToString(),

                FullName = model.FullName,
                Email = normalizedEmail,
                PhoneNumber = model.PhoneNumber ?? string.Empty,
                CitizenId = normalizedCitizenId,

                // Tuyệt đối không nhận Role từ client.
                Role = "Admin",

                // Đáp ứng cột NOT NULL hiện tại của bảng Users.
                CitizenIdImage = string.Empty,

                IsActive = true,
                HasPassword = true,
                MustChangePassword = true,
                PasswordChangedAt = null,

                // Chỉ lưu BCrypt hash, không lưu mật khẩu thuần.
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password),

                CreatedAt = now,
                CreatedBy = currentUserId,
                UpdatedAt = null,
                UpdatedBy = null
            };

            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                _context.Users.Add(admin);

                // Admin được hệ thống cấp toàn quyền theo cơ chế phân quyền hiện tại.
                // Không tạo UserPermissions cho tài khoản Admin mới.

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            await LogAdminActivityAsync(
                "Create",
                $"Đã tạo tài khoản quản trị viên \"{admin.FullName}\" ({admin.Email}).",
                admin,
                cancellationToken);

            TempData["Success"] =
                $"Đã tạo tài khoản quản trị viên \"{admin.FullName}\" thành công.";

            return RedirectToAction(nameof(Admins));
        }

        // =========================================================
        // EDIT - GET
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var staff = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id && x.Role == "Staff",
                    cancellationToken);

            if (staff == null)
                return NotFound();

            var activePermissions =
                await GetActivePermissionsAsync(cancellationToken);

            var allowedPermissionIds = activePermissions
                .Select(x => x.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var existingPermissionIds = await _context.UserPermissions
                .AsNoTracking()
                .Where(x => x.UserId == staff.Id)
                .Select(x => x.PermissionId)
                .ToListAsync(cancellationToken);

            var selectedPermissionIds = existingPermissionIds
                .Where(allowedPermissionIds.Contains)
                .ToList();

            var model = new StaffEditViewModel
            {
                Id = staff.Id,
                FullName = staff.FullName ?? string.Empty,
                Email = staff.Email ?? string.Empty,
                PhoneNumber = staff.PhoneNumber,
                CitizenId = staff.CitizenId,
                IsActive = staff.IsActive,
                PermissionIds = selectedPermissionIds
            };

            await LoadPermissionsAsync(
                selectedPermissionIds,
                cancellationToken);

            return View(model);
        }

        // =========================================================
        // EDIT - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            StaffEditViewModel model,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(model.Id))
                return NotFound();

            if (!ModelState.IsValid)
            {
                await LoadPermissionsAsync(
                    model.PermissionIds,
                    cancellationToken);

                return View(model);
            }

            var staff = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == model.Id && x.Role == "Staff",
                    cancellationToken);

            if (staff == null)
                return NotFound();

            var normalizedEmail = model.Email.Trim().ToLowerInvariant();

            var emailExists = await _context.Users
                .AnyAsync(
                    x => x.Id != model.Id &&
                         x.Email != null &&
                         x.Email.ToLower() == normalizedEmail,
                    cancellationToken);

            if (emailExists)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "Email đã tồn tại trong hệ thống.");

                await LoadPermissionsAsync(
                    model.PermissionIds,
                    cancellationToken);

                return View(model);
            }

            var normalizedCitizenId = model.CitizenId.Trim();

            var citizenIdExists = await _context.Users
                .AnyAsync(
                    x => x.Id != model.Id &&
                         x.CitizenId == normalizedCitizenId,
                    cancellationToken);

            if (citizenIdExists)
            {
                ModelState.AddModelError(
                    nameof(model.CitizenId),
                    "Số CCCD này đã được sử dụng.");

                await LoadPermissionsAsync(
                    model.PermissionIds,
                    cancellationToken);

                return View(model);
            }

            var currentUserId = GetCurrentUserId();

            var validPermissions = await GetValidPermissionsAsync(
                model.PermissionIds,
                cancellationToken);

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                // Bảo đảm tài khoản này luôn là Staff.
                staff.Role = "Staff";

                staff.FullName = model.FullName.Trim();
                staff.Email = normalizedEmail;
                staff.PhoneNumber = model.PhoneNumber?.Trim() ?? string.Empty;
                staff.CitizenId = normalizedCitizenId;

                staff.IsActive = model.IsActive;
                staff.UpdatedAt = DateTime.UtcNow;
                staff.UpdatedBy = currentUserId;

                var currentPermissions = await _context.UserPermissions
                    .Where(x => x.UserId == staff.Id)
                    .ToListAsync(cancellationToken);

                _context.UserPermissions.RemoveRange(currentPermissions);

                foreach (var permission in validPermissions)
                {
                    _context.UserPermissions.Add(new UserPermission
                    {
                        UserId = staff.Id,
                        PermissionId = permission.Id,
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = currentUserId
                    });
                }

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }

            await LogStaffActivityAsync(
                "Update",
                $"Đã cập nhật thông tin và phân quyền cho cán bộ \"{staff.FullName}\" ({staff.Email}).",
                staff,
                cancellationToken);

            TempData["Success"] =
                $"Đã cập nhật tài khoản \"{staff.FullName}\".";

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // TOGGLE STATUS
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return Json(new
                {
                    success = false,
                    message = "Mã tài khoản không hợp lệ."
                });
            }

            var currentUserId = GetCurrentUserId();

            var staff = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == id && x.Role == "Staff",
                    cancellationToken);

            if (staff == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy tài khoản cán bộ."
                });
            }

            if (string.Equals(
                currentUserId,
                staff.Id,
                StringComparison.OrdinalIgnoreCase))
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không thể tự khóa tài khoản đang đăng nhập."
                });
            }

            staff.IsActive = !staff.IsActive;
            staff.UpdatedAt = DateTime.UtcNow;
            staff.UpdatedBy = currentUserId;

            await _context.SaveChangesAsync(cancellationToken);

            await LogStaffActivityAsync(
                staff.IsActive ? "Unlock" : "Lock",
                staff.IsActive
                    ? $"Đã mở khóa tài khoản cán bộ \"{staff.FullName}\"."
                    : $"Đã khóa tài khoản cán bộ \"{staff.FullName}\".",
                staff,
                cancellationToken);

            return Json(new
            {
                success = true,
                isActive = staff.IsActive,
                message = staff.IsActive
                    ? $"Đã mở khóa tài khoản \"{staff.FullName}\"."
                    : $"Đã khóa tài khoản \"{staff.FullName}\"."
            });
        }

        // =========================================================
        // RESET PASSWORD
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(
            ResetStaffPasswordViewModel model,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return Json(new
                {
                    success = false,
                    message = "Mật khẩu mới không hợp lệ."
                });
            }

            if (string.IsNullOrWhiteSpace(model.Id))
            {
                return Json(new
                {
                    success = false,
                    message = "Mã tài khoản không hợp lệ."
                });
            }

            var staff = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == model.Id && x.Role == "Staff",
                    cancellationToken);

            if (staff == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy tài khoản cán bộ."
                });
            }

            // Chỉ lưu BCrypt hash, tuyệt đối không ghi mật khẩu vào nhật ký.
            staff.PasswordHash =
                BCrypt.Net.BCrypt.HashPassword(model.NewPassword);

            staff.HasPassword = true;
            staff.PasswordChangedAt = DateTime.UtcNow;
            staff.MustChangePassword = true;

            staff.UpdatedAt = DateTime.UtcNow;
            staff.UpdatedBy = GetCurrentUserId();

            await _context.SaveChangesAsync(cancellationToken);

            await LogStaffActivityAsync(
                "ResetPassword",
                $"Đã đặt lại mật khẩu cho tài khoản cán bộ \"{staff.FullName}\".",
                staff,
                cancellationToken);

            return Json(new
            {
                success = true,
                message =
                    $"Đã đặt lại mật khẩu cho \"{staff.FullName}\"."
            });
        }

        // =========================================================
        // DELETE - SOFT DELETE / DEACTIVATE
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return Json(new
                {
                    success = false,
                    message = "Mã tài khoản không hợp lệ."
                });
            }

            var currentUserId = GetCurrentUserId();

            var staff = await _context.Users
                .FirstOrDefaultAsync(
                    x => x.Id == id && x.Role == "Staff",
                    cancellationToken);

            if (staff == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy tài khoản cán bộ."
                });
            }

            if (string.Equals(
                currentUserId,
                staff.Id,
                StringComparison.OrdinalIgnoreCase))
            {
                return Json(new
                {
                    success = false,
                    message = "Bạn không thể vô hiệu hóa tài khoản đang đăng nhập."
                });
            }

            // Không xóa cứng để giữ lịch sử và dữ liệu liên quan.
            staff.IsActive = false;
            staff.UpdatedAt = DateTime.UtcNow;
            staff.UpdatedBy = currentUserId;

            await _context.SaveChangesAsync(cancellationToken);

            await LogStaffActivityAsync(
                "Deactivate",
                $"Đã vô hiệu hóa tài khoản cán bộ \"{staff.FullName}\".",
                staff,
                cancellationToken);

            return Json(new
            {
                success = true,
                message =
                    $"Đã vô hiệu hóa tài khoản cán bộ \"{staff.FullName}\"."
            });
        }
    }

    // =============================================================
    // CREATE STAFF VIEW MODEL
    // =============================================================

    public sealed class StaffCreateViewModel
    {
        [Required(ErrorMessage = "Họ và tên là bắt buộc.")]
        [StringLength(
            200,
            ErrorMessage = "Họ và tên không được vượt quá 200 ký tự.")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email là bắt buộc.")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(
            255,
            ErrorMessage = "Email không được vượt quá 255 ký tự.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu là bắt buộc.")]
        [StringLength(
            100,
            MinimumLength = 8,
            ErrorMessage = "Mật khẩu phải có từ 8 đến 100 ký tự.")]
        public string Password { get; set; } = string.Empty;

        [StringLength(
            30,
            ErrorMessage = "Số điện thoại không được vượt quá 30 ký tự.")]
        public string? PhoneNumber { get; set; }

        [Required(ErrorMessage = "Số CCCD là bắt buộc.")]
        [RegularExpression(
            @"^\d{12}$",
            ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số.")]
        public string CitizenId { get; set; } = string.Empty;

        public List<string> PermissionIds { get; set; } = new();
    }

    // =============================================================
    // CREATE ADMIN VIEW MODEL
    // =============================================================

    public sealed class AdminCreateViewModel
    {
        [Required(ErrorMessage = "Họ và tên là bắt buộc.")]
        [StringLength(
            200,
            ErrorMessage = "Họ và tên không được vượt quá 200 ký tự.")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email là bắt buộc.")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(
            255,
            ErrorMessage = "Email không được vượt quá 255 ký tự.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu là bắt buộc.")]
        [StringLength(
            100,
            MinimumLength = 8,
            ErrorMessage = "Mật khẩu phải có từ 8 đến 100 ký tự.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu.")]
        [Compare(
            nameof(Password),
            ErrorMessage = "Xác nhận mật khẩu không khớp.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;

        [StringLength(
            30,
            ErrorMessage = "Số điện thoại không được vượt quá 30 ký tự.")]
        public string? PhoneNumber { get; set; }

        // Không bắt buộc đối với tài khoản Admin.
        // Nếu nhập thì phải đủ đúng 12 chữ số.
        [StringLength(
            12,
            MinimumLength = 12,
            ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số.")]
        [RegularExpression(
            @"^\d{12}$",
            ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số.")]
        public string? CitizenId { get; set; }
    }

    // =============================================================
    // EDIT STAFF VIEW MODEL
    // =============================================================

    public sealed class StaffEditViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "Họ và tên là bắt buộc.")]
        [StringLength(
            200,
            ErrorMessage = "Họ và tên không được vượt quá 200 ký tự.")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email là bắt buộc.")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(
            255,
            ErrorMessage = "Email không được vượt quá 255 ký tự.")]
        public string Email { get; set; } = string.Empty;

        [StringLength(
            30,
            ErrorMessage = "Số điện thoại không được vượt quá 30 ký tự.")]
        public string? PhoneNumber { get; set; }

        [Required(ErrorMessage = "Số CCCD là bắt buộc.")]
        [RegularExpression(
            @"^\d{12}$",
            ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số.")]
        public string CitizenId { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public List<string> PermissionIds { get; set; } = new();
    }

    // =============================================================
    // RESET PASSWORD VIEW MODEL
    // =============================================================

    public sealed class ResetStaffPasswordViewModel
    {
        [Required]
        public string Id { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mật khẩu mới là bắt buộc.")]
        [StringLength(
            100,
            MinimumLength = 8,
            ErrorMessage = "Mật khẩu phải có từ 8 đến 100 ký tự.")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
