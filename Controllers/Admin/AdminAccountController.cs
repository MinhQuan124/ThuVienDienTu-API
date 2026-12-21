using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using BCrypt.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Controllers.Admin;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuAdmin.Controllers
{
    /// <summary>
    /// Quản lý tài khoản cá nhân của Admin và Staff đang đăng nhập.
    ///
    /// Chức năng:
    /// - Xem thông tin tài khoản
    /// - Cập nhật thông tin cá nhân
    /// - Đổi mật khẩu
    ///
    /// Không cho phép thay đổi tại đây:
    /// - Role
    /// - Status
    /// - CitizenId
    /// - CreatedAt
    /// - LastLoginAt
    ///
    /// Quyền truy cập:
    /// - Admin
    /// - Staff
    /// </summary>
    public class AdminAccountController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<AdminAccountController> _logger;

        private const string RoleAdmin = "Admin";
        private const string RoleStaff = "Staff";

        public AdminAccountController(
            AppDbContext context,
            ILogger<AdminAccountController> logger)
        {
            _context = context;
            _logger = logger;
        }


        // =========================================================
        // THÔNG TIN TÀI KHOẢN
        // GET: /AdminAccount
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken = default)
        {
            var userId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }

            var user = await GetCurrentStaffOrAdminAsync(
                userId,
                cancellationToken);

            if (user == null)
            {
                _logger.LogWarning(
                    "Không tìm thấy tài khoản Admin/Staff đang đăng nhập. UserId: {UserId}",
                    userId);

                return NotFound();
            }

            var model = new AdminAccountViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                CitizenId = user.CitizenId,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                PhoneNumber = user.PhoneNumber,
                Email = user.Email,
                Role = user.Role,
                Status = user.Status,
                Organization = user.Organization,
                Avatar = user.Avatar,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                LastLoginAt = user.LastLoginAt,
                PasswordChangedAt = user.PasswordChangedAt,
                HasPassword = user.HasPassword
            };

            return View(model);
        }


        // =========================================================
        // CẬP NHẬT THÔNG TIN
        // GET: /AdminAccount/Edit
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Edit(
            CancellationToken cancellationToken = default)
        {
            var userId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }

            var user = await GetCurrentStaffOrAdminAsync(
                userId,
                cancellationToken);

            if (user == null)
            {
                return NotFound();
            }

            if (!IsAccountActive(user.IsActive, user.Status))
            {
                TempData["Error"] =
                    "Tài khoản hiện không ở trạng thái hoạt động.";

                return RedirectToAction(nameof(Index));
            }

            var model = new UpdateAdminProfileViewModel
            {
                FullName = user.FullName,
                CitizenId = user.CitizenId,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                PhoneNumber = user.PhoneNumber,
                Email = user.Email,
                Organization = user.Organization
            };

            return View(model);
        }


        // =========================================================
        // CẬP NHẬT THÔNG TIN
        // POST: /AdminAccount/Edit
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            UpdateAdminProfileViewModel model,
            CancellationToken cancellationToken = default)
        {
            NormalizeProfileModel(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }

            var user = await GetCurrentStaffOrAdminAsync(
                userId,
                cancellationToken);

            if (user == null)
            {
                return NotFound();
            }

            if (!IsAccountActive(user.IsActive, user.Status))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản hiện không ở trạng thái hoạt động.");

                return View(model);
            }


            // =====================================================
            // CCCD: KHÔNG BẮT BUỘC NHƯNG CHO PHÉP BỔ SUNG/CẬP NHẬT
            // Nếu để trống thì giữ nguyên CCCD hiện có.
            // =====================================================

            if (!string.IsNullOrWhiteSpace(model.CitizenId))
            {
                var normalizedCitizenId = model.CitizenId.Trim();

                var citizenIdExists = await _context.Users
                    .AsNoTracking()
                    .AnyAsync(
                        x => x.Id != user.Id &&
                             x.CitizenId == normalizedCitizenId,
                        cancellationToken);

                if (citizenIdExists)
                {
                    ModelState.AddModelError(
                        nameof(model.CitizenId),
                        "Số CCCD này đã được sử dụng cho tài khoản khác.");

                    return View(model);
                }

                user.CitizenId = normalizedCitizenId;
            }

            // =====================================================
            // CẬP NHẬT THÔNG TIN ĐƯỢC PHÉP
            // =====================================================

            user.FullName = model.FullName.Trim();

            user.DateOfBirth =
                model.DateOfBirth?.Date;

            user.Gender =
                string.IsNullOrWhiteSpace(model.Gender)
                    ? null
                    : model.Gender.Trim();

            // Database production hiện đặt PhoneNumber là NOT NULL.
            // Vì vậy khi người dùng để trống, lưu chuỗi rỗng thay vì NULL.
            user.PhoneNumber =
                model.PhoneNumber?.Trim() ?? string.Empty;

            // Email đăng nhập không được thay đổi tại chức năng cập nhật hồ sơ.
            // Bỏ qua model.Email để tránh POST giả mạo cập nhật email tài khoản.

            user.Organization =
                string.IsNullOrWhiteSpace(model.Organization)
                    ? null
                    : model.Organization.Trim();

            user.UpdatedAt = DateTime.UtcNow;
            user.UpdatedBy = user.Id;


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Xung đột khi cập nhật thông tin tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Thông tin tài khoản đã được thay đổi bởi một phiên khác. Vui lòng tải lại trang và thử lại.");

                return View(model);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi database khi cập nhật thông tin tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật thông tin tài khoản lúc này. Vui lòng thử lại.");

                return View(model);
            }

            TempData["Success"] =
                "Cập nhật thông tin tài khoản thành công.";

            return RedirectToAction(nameof(Index));
        }


        // =========================================================
        // ĐỔI MẬT KHẨU - GET
        // GET: /AdminAccount/ChangePassword
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> ChangePassword(
            CancellationToken cancellationToken = default)
        {
            var userId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }

            var user = await GetCurrentStaffOrAdminAsync(
                userId,
                cancellationToken);

            if (user == null)
            {
                return NotFound();
            }

            if (!IsAccountActive(user.IsActive, user.Status))
            {
                TempData["Error"] =
                    "Tài khoản hiện không ở trạng thái hoạt động.";

                return RedirectToAction(nameof(Index));
            }

            return View(
                new ChangeAdminPasswordViewModel());
        }


        // =========================================================
        // ĐỔI MẬT KHẨU - POST
        // POST: /AdminAccount/ChangePassword
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            ChangeAdminPasswordViewModel model,
            CancellationToken cancellationToken = default)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = GetCurrentUserId();

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge(
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }

            var user = await GetCurrentStaffOrAdminAsync(
                userId,
                cancellationToken);

            if (user == null)
            {
                return NotFound();
            }


            // =====================================================
            // KIỂM TRA TRẠNG THÁI
            // =====================================================

            if (!IsAccountActive(user.IsActive, user.Status))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản hiện không ở trạng thái hoạt động.");

                return View(model);
            }


            // =====================================================
            // KIỂM TRA PASSWORD HASH
            // =====================================================

            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản chưa có mật khẩu. Vui lòng liên hệ quản trị hệ thống.");

                return View(model);
            }


            // =====================================================
            // KIỂM TRA MẬT KHẨU HIỆN TẠI
            // =====================================================

            bool currentPasswordValid;

            try
            {
                currentPasswordValid =
                    BCrypt.Net.BCrypt.Verify(
                        model.CurrentPassword,
                        user.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xác thực mật khẩu tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể xác thực mật khẩu hiện tại.");

                return View(model);
            }

            if (!currentPasswordValid)
            {
                ModelState.AddModelError(
                    nameof(model.CurrentPassword),
                    "Mật khẩu hiện tại không chính xác.");

                return View(model);
            }


            // =====================================================
            // KHÔNG CHO DÙNG LẠI MẬT KHẨU CŨ
            // =====================================================

            try
            {
                if (BCrypt.Net.BCrypt.Verify(
                    model.NewPassword,
                    user.PasswordHash))
                {
                    ModelState.AddModelError(
                        nameof(model.NewPassword),
                        "Mật khẩu mới phải khác mật khẩu hiện tại.");

                    return View(model);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi kiểm tra mật khẩu mới của tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể kiểm tra mật khẩu mới.");

                return View(model);
            }


            // =====================================================
            // TẠO PASSWORD HASH MỚI
            // =====================================================

            string newPasswordHash;

            try
            {
                newPasswordHash =
                    BCrypt.Net.BCrypt.HashPassword(
                        model.NewPassword);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi tạo password hash cho tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể tạo mật khẩu mới.");

                return View(model);
            }


            // =====================================================
            // CẬP NHẬT
            // =====================================================

            user.PasswordHash = newPasswordHash;
            user.HasPassword = true;
            user.MustChangePassword = false;
            user.PasswordChangedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            user.UpdatedBy = user.Id;


            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Xung đột khi đổi mật khẩu tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản đã được thay đổi bởi một phiên khác. Vui lòng thử lại.");

                return View(model);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi database khi đổi mật khẩu tài khoản {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật mật khẩu lúc này. Vui lòng thử lại.");

                return View(model);
            }


            // =====================================================
            // ĐĂNG XUẤT PHIÊN HIỆN TẠI
            // =====================================================

            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            TempData["Success"] =
                "Đổi mật khẩu thành công. Vui lòng đăng nhập lại bằng mật khẩu mới.";

            return RedirectToAction(
                "Login",
                "Admin");
        }


        // =========================================================
        // HELPER
        // LẤY USER ID ĐANG ĐĂNG NHẬP
        // =========================================================

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(
                ClaimTypes.NameIdentifier);
        }


        // =========================================================
        // HELPER
        // LẤY TÀI KHOẢN ADMIN / STAFF
        // =========================================================

        private async Task<ThuVienDienTuApi.Models.User?>
            GetCurrentStaffOrAdminAsync(
                string userId,
                CancellationToken cancellationToken)
        {
            return await _context.Users
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == userId &&
                        (
                            x.Role == RoleAdmin ||
                            x.Role == RoleStaff
                        ),
                    cancellationToken);
        }


        // =========================================================
        // HELPER
        // KIỂM TRA TÀI KHOẢN ĐANG HOẠT ĐỘNG
        // =========================================================

        private static bool IsAccountActive(
            bool isActive,
            string? status)
        {
            if (!isActive)
            {
                return false;
            }

            if (string.Equals(
                status,
                "Locked",
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(
                status,
                "Deleted",
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }


        // =========================================================
        // HELPER
        // CHUẨN HÓA FORM PROFILE
        // =========================================================

        private static void NormalizeProfileModel(
            UpdateAdminProfileViewModel model)
        {
            model.FullName =
                model.FullName?.Trim() ?? string.Empty;

            model.CitizenId =
                string.IsNullOrWhiteSpace(model.CitizenId)
                    ? null
                    : model.CitizenId.Trim();

            model.Gender =
                string.IsNullOrWhiteSpace(model.Gender)
                    ? null
                    : model.Gender.Trim();

            // Chuẩn hóa số điện thoại tùy chọn.
            // Không gán NULL vì cột Users.PhoneNumber trong DB hiện NOT NULL.
            model.PhoneNumber =
                model.PhoneNumber?.Trim() ?? string.Empty;

            model.Email =
                string.IsNullOrWhiteSpace(model.Email)
                    ? null
                    : model.Email.Trim();

            model.Organization =
                string.IsNullOrWhiteSpace(model.Organization)
                    ? null
                    : model.Organization.Trim();
        }
    }


    // =============================================================
    // VIEW MODEL
    // THÔNG TIN TÀI KHOẢN
    // =============================================================

    public class AdminAccountViewModel
    {
        public string Id { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        public string CitizenId { get; set; } = string.Empty;

        public DateTime? DateOfBirth { get; set; }

        public string? Gender { get; set; }

        public string PhoneNumber { get; set; } = string.Empty;

        public string? Email { get; set; }

        public string Role { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public string? Organization { get; set; }

        public string? Avatar { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public DateTime? LastLoginAt { get; set; }

        public DateTime? PasswordChangedAt { get; set; }

        public bool HasPassword { get; set; }
    }


    // =============================================================
    // VIEW MODEL
    // CẬP NHẬT THÔNG TIN
    // =============================================================

    public class UpdateAdminProfileViewModel
    {
        [Required(
            ErrorMessage = "Vui lòng nhập họ và tên.")]
        [StringLength(
            100,
            ErrorMessage = "Họ và tên không được vượt quá 100 ký tự.")]
        public string FullName { get; set; } = string.Empty;


        [StringLength(
            12,
            MinimumLength = 12,
            ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số.")]
        [RegularExpression(
            @"^\d{12}$",
            ErrorMessage = "Số CCCD phải gồm đúng 12 chữ số.")]
        public string? CitizenId { get; set; }


        [DataType(DataType.Date)]
        public DateTime? DateOfBirth { get; set; }


        [StringLength(
            10,
            ErrorMessage = "Giới tính không hợp lệ.")]
        public string? Gender { get; set; }


        [StringLength(
            15,
            ErrorMessage = "Số điện thoại không hợp lệ.")]
        public string? PhoneNumber { get; set; }


        [EmailAddress(
            ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(
            255,
            ErrorMessage = "Email không được vượt quá 255 ký tự.")]
        public string? Email { get; set; }


        [StringLength(
            200,
            ErrorMessage = "Tên đơn vị không được vượt quá 200 ký tự.")]
        public string? Organization { get; set; }
    }


    // =============================================================
    // VIEW MODEL
    // ĐỔI MẬT KHẨU
    // =============================================================

    public class ChangeAdminPasswordViewModel
    {
        [Required(
            ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = string.Empty;


        [Required(
            ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
        [StringLength(
            100,
            MinimumLength = 8,
            ErrorMessage = "Mật khẩu phải có từ 8 đến 100 ký tự.")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;


        [Required(
            ErrorMessage = "Vui lòng xác nhận mật khẩu mới.")]
        [Compare(
            nameof(NewPassword),
            ErrorMessage = "Xác nhận mật khẩu không khớp.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}