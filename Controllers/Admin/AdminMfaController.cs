
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services.Security;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [Authorize(
        AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme,
        Roles = "Admin,Staff")]
    public class AdminMfaController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly TotpService _totpService;
        private readonly ILoginAttemptService _loginAttemptService;
        private readonly IMfaRecoveryCodeService _recoveryCodeService;
        private readonly ILogger<AdminMfaController> _logger;

        private const int PendingSecretLifetimeMinutes = 10;

        public AdminMfaController(
            AppDbContext context,
            TotpService totpService,
            ILoginAttemptService loginAttemptService,
            IMfaRecoveryCodeService recoveryCodeService,
            ILogger<AdminMfaController> logger)
        {
            _context = context;
            _totpService = totpService;
            _loginAttemptService = loginAttemptService;
            _recoveryCodeService = recoveryCodeService;
            _logger = logger;
        }

        // =========================================================
        // INDEX - TRẠNG THÁI MFA
        // GET: /AdminMfa
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            DateTime? localTime = null;

            if (user.MfaEnabledAt.HasValue)
            {
                localTime = ConvertUtcToVietnamTime(
                    user.MfaEnabledAt.Value);
            }

            var remainingRecoveryCodes = user.IsMfaEnabled
                ? await _recoveryCodeService.GetRemainingCountAsync(user.Id, cancellationToken)
                : 0;

            var model = new AdminMfaIndexViewModel
            {
                IsMfaEnabled = user.IsMfaEnabled,
                MfaEnabledAt = user.MfaEnabledAt,
                MfaEnabledAtLocal = localTime,
                RemainingRecoveryCodes = remainingRecoveryCodes
            };

            return View(model);
        }

        // =========================================================
        // SETUP - GET
        // GET: /AdminMfa/Setup
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Setup(
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            if (user.IsMfaEnabled)
            {
                TempData["Error"] =
                    "Tài khoản đã kích hoạt xác thực hai lớp.";

                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) &&
                user.MfaPendingExpiresAt.HasValue &&
                user.MfaPendingExpiresAt.Value > now)
            {
                try
                {
                    var secret = _totpService.UnprotectSecret(
                        user.MfaPendingSecretProtected);

                    return View(
                        BuildSetupViewModel(user, secret));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Không thể giải mã Secret MFA đang chờ. UserId: {UserId}",
                        user.Id);

                    user.MfaPendingSecretProtected = null;
                    user.MfaPendingExpiresAt = null;

                    await _context.SaveChangesAsync(
                        cancellationToken);
                }
            }

            if (!string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) ||
                user.MfaPendingExpiresAt.HasValue)
            {
                user.MfaPendingSecretProtected = null;
                user.MfaPendingExpiresAt = null;

                await _context.SaveChangesAsync(
                    cancellationToken);
            }

            return View(new AdminMfaSetupViewModel());
        }

        // =========================================================
        // SETUP - POST
        // POST: /AdminMfa/Setup
        // XÁC THỰC MẬT KHẨU VÀ TẠO SECRET
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Setup(
            string? password,
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            if (user.IsMfaEnabled)
            {
                TempData["Error"] =
                    "MFA đã được kích hoạt cho tài khoản này.";

                return RedirectToAction(nameof(Index));
            }

            var setupPasswordKey = BuildAttemptKey("mfa:setup-password", user.Id);

            if (IsAttemptLocked(setupPasswordKey))
            {
                TempData["Error"] = GetLockoutMessage(setupPasswordKey);
                return RedirectToAction(nameof(Setup));
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                TempData["Error"] = "Vui lòng nhập mật khẩu hiện tại.";
                return RedirectToAction(nameof(Setup));
            }

            if (password.Length > 256)
            {
                TempData["Error"] = "Mật khẩu không được vượt quá 256 ký tự.";
                return RedirectToAction(nameof(Setup));
            }

            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                TempData["Error"] =
                    "Tài khoản chưa có mật khẩu hợp lệ. Vui lòng liên hệ quản trị hệ thống.";
                return RedirectToAction(nameof(Setup));
            }

            bool passwordValid;

            try
            {
                passwordValid = BCrypt.Net.BCrypt.Verify(
                    password,
                    user.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xác thực mật khẩu khi đăng ký MFA. UserId: {UserId}",
                    user.Id);

                TempData["Error"] =
                    "Không thể xác thực mật khẩu lúc này.";

                return RedirectToAction(nameof(Setup));
            }

            if (!passwordValid)
            {
                _loginAttemptService.RegisterFailedAttempt(setupPasswordKey);
                TempData["Error"] =
                    "Mật khẩu hiện tại không chính xác. " +
                    GetRemainingAttemptsMessage(setupPasswordKey);

                return RedirectToAction(nameof(Setup));
            }

            _loginAttemptService.Reset(setupPasswordKey);

            var secret = _totpService.GenerateSecret();

            user.MfaPendingSecretProtected =
                _totpService.ProtectSecret(secret);

            user.MfaPendingExpiresAt =
                DateTime.UtcNow.AddMinutes(
                    PendingSecretLifetimeMinutes);

            user.UpdatedAt = DateTime.UtcNow;
            user.UpdatedBy = user.Id;

            await _context.SaveChangesAsync(
                cancellationToken);

            _logger.LogInformation(
                "Đã tạo phiên đăng ký MFA. UserId: {UserId}, Role: {Role}",
                user.Id,
                user.Role);

            return View(
                "Setup",
                BuildSetupViewModel(user, secret));
        }

        // =========================================================
        // CONFIRM SETUP - POST
        // POST: /AdminMfa/ConfirmSetup
        // XÁC NHẬN OTP VÀ KÍCH HOẠT MFA
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmSetup(
            string? code,
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            if (user.IsMfaEnabled)
            {
                TempData["Error"] =
                    "MFA đã được kích hoạt.";

                return RedirectToAction(nameof(Index));
            }

            var setupOtpKey = BuildAttemptKey("mfa:setup-otp", user.Id);

            if (IsAttemptLocked(setupOtpKey))
            {
                TempData["Error"] = GetLockoutMessage(setupOtpKey);
                return RedirectToAction(nameof(Setup));
            }

            var now = DateTime.UtcNow;

            if (string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) ||
                !user.MfaPendingExpiresAt.HasValue ||
                user.MfaPendingExpiresAt.Value <= now)
            {
                TempData["Error"] =
                    "Phiên đăng ký MFA đã hết hạn. Vui lòng đăng ký lại.";

                return RedirectToAction(nameof(Setup));
            }

            if (!IsValidOtpFormat(code))
            {
                _loginAttemptService.RegisterFailedAttempt(setupOtpKey);
                TempData["Error"] =
                    "Mã xác thực phải gồm đúng 6 chữ số. " +
                    GetRemainingAttemptsMessage(setupOtpKey);

                return RedirectToAction(nameof(Setup));
            }

            string secret;

            try
            {
                secret = _totpService.UnprotectSecret(
                    user.MfaPendingSecretProtected);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể giải mã Secret MFA khi xác nhận. UserId: {UserId}",
                    user.Id);

                user.MfaPendingSecretProtected = null;
                user.MfaPendingExpiresAt = null;

                await _context.SaveChangesAsync(
                    cancellationToken);

                TempData["Error"] =
                    "Không thể xác nhận MFA. Vui lòng đăng ký lại.";

                return RedirectToAction(nameof(Setup));
            }

            if (!_totpService.TryVerifyCode(
                    secret,
                    code,
                    out var matchedTimeStep))
            {
                _loginAttemptService.RegisterFailedAttempt(setupOtpKey);
                TempData["Error"] =
                    "Mã xác thực không chính xác hoặc đã hết hạn. " +
                    GetRemainingAttemptsMessage(setupOtpKey);

                return RedirectToAction(nameof(Setup));
            }

            var pendingSecret =
                user.MfaPendingSecretProtected;

            var pendingExpiresAt =
                user.MfaPendingExpiresAt;

            var affectedRows = await _context.Users
                .Where(x =>
                    x.Id == user.Id &&
                    (x.Role == "Admin" || x.Role == "Staff") &&
                    x.IsActive &&
                    (x.Status == null ||
                     (x.Status != "Locked" && x.Status != "Deleted")) &&
                    !x.IsMfaEnabled &&
                    x.MfaPendingSecretProtected == pendingSecret &&
                    x.MfaPendingExpiresAt == pendingExpiresAt &&
                    x.MfaPendingExpiresAt.HasValue &&
                    x.MfaPendingExpiresAt.Value > now &&
                    (x.MfaLastUsedTimeStep == null ||
                     x.MfaLastUsedTimeStep < matchedTimeStep))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        x => x.IsMfaEnabled,
                        true)
                    .SetProperty(
                        x => x.MfaSecretProtected,
                        pendingSecret)
                    .SetProperty(
                        x => x.MfaPendingSecretProtected,
                        (string?)null)
                    .SetProperty(
                        x => x.MfaPendingExpiresAt,
                        (DateTime?)null)
                    .SetProperty(
                        x => x.MfaEnabledAt,
                        now)
                    .SetProperty(
                        x => x.MfaLastUsedTimeStep,
                        (long?)matchedTimeStep)
                    .SetProperty(
                        x => x.UpdatedAt,
                        now)
                    .SetProperty(
                        x => x.UpdatedBy,
                        user.Id),
                    cancellationToken);

            if (affectedRows != 1)
            {
                TempData["Error"] =
                    "Không thể kích hoạt MFA. Trạng thái tài khoản đã thay đổi hoặc mã OTP đã được sử dụng.";

                return RedirectToAction(nameof(Index));
            }

            _loginAttemptService.Reset(setupOtpKey);

            _logger.LogInformation(
                "Tài khoản đã kích hoạt MFA thành công. UserId: {UserId}, Role: {Role}",
                user.Id,
                user.Role);

            TempData["Success"] =
                "Kích hoạt xác thực hai lớp thành công.";

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // CHANGE DEVICE - GET
        // GET: /AdminMfa/ChangeDevice
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> ChangeDevice(
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            if (!user.IsMfaEnabled ||
                string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                TempData["Error"] =
                    "Tài khoản chưa kích hoạt MFA hoặc cấu hình MFA không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            var now = DateTime.UtcNow;

            if (!string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) &&
                user.MfaPendingExpiresAt.HasValue &&
                user.MfaPendingExpiresAt.Value > now)
            {
                try
                {
                    var pendingSecret = _totpService.UnprotectSecret(
                        user.MfaPendingSecretProtected);

                    return View(
                        BuildChangeDeviceViewModel(
                            user,
                            pendingSecret));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Không thể giải mã Secret đổi thiết bị MFA. UserId: {UserId}",
                        user.Id);
                }
            }

            // Xóa dữ liệu Secret tạm cũ hoặc không hợp lệ.
            if (!string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) ||
                user.MfaPendingExpiresAt.HasValue)
            {
                user.MfaPendingSecretProtected = null;
                user.MfaPendingExpiresAt = null;

                await _context.SaveChangesAsync(
                    cancellationToken);
            }

            return View(new AdminMfaChangeDeviceViewModel());
        }

        // =========================================================
        // CHANGE DEVICE - BEGIN
        // POST: /AdminMfa/BeginChangeDevice
        // XÁC THỰC MẬT KHẨU + OTP THIẾT BỊ CŨ
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BeginChangeDevice(
            string? password,
            string? currentCode,
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            if (!user.IsMfaEnabled ||
                string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                TempData["Error"] =
                    "Tài khoản chưa kích hoạt MFA hoặc cấu hình MFA không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            var changePasswordKey = BuildAttemptKey("mfa:change-password", user.Id);
            var changeOldOtpKey = BuildAttemptKey("mfa:change-old-otp", user.Id);

            if (IsAttemptLocked(changePasswordKey))
            {
                ModelState.AddModelError("Password", GetLockoutMessage(changePasswordKey));
                return View("ChangeDevice", new AdminMfaChangeDeviceViewModel());
            }

            if (IsAttemptLocked(changeOldOtpKey))
            {
                ModelState.AddModelError("CurrentCode", GetLockoutMessage(changeOldOtpKey));
                return View("ChangeDevice", new AdminMfaChangeDeviceViewModel());
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError(
                    "Password",
                    "Vui lòng nhập mật khẩu hiện tại.");
                return View("ChangeDevice", new AdminMfaChangeDeviceViewModel());
            }

            if (password.Length > 256)
            {
                ModelState.AddModelError(
                    "Password",
                    "Mật khẩu không được vượt quá 256 ký tự.");
                return View("ChangeDevice", new AdminMfaChangeDeviceViewModel());
            }

            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản chưa có mật khẩu hợp lệ. Vui lòng liên hệ quản trị hệ thống.");
                return View("ChangeDevice", new AdminMfaChangeDeviceViewModel());
            }

            bool passwordValid;

            try
            {
                passwordValid = BCrypt.Net.BCrypt.Verify(
                    password,
                    user.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xác thực mật khẩu khi đổi thiết bị MFA. UserId: {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể xác thực mật khẩu lúc này.");

                return View(
                    "ChangeDevice",
                    new AdminMfaChangeDeviceViewModel());
            }

            if (!passwordValid)
            {
                _loginAttemptService.RegisterFailedAttempt(changePasswordKey);
                ModelState.AddModelError(
                    "Password",
                    "Mật khẩu hiện tại không chính xác. " +
                    GetRemainingAttemptsMessage(changePasswordKey));

                return View(
                    "ChangeDevice",
                    new AdminMfaChangeDeviceViewModel());
            }

            _loginAttemptService.Reset(changePasswordKey);

            if (!IsValidOtpFormat(currentCode))
            {
                _loginAttemptService.RegisterFailedAttempt(changeOldOtpKey);
                ModelState.AddModelError(
                    "CurrentCode",
                    "Mã OTP thiết bị hiện tại phải gồm đúng 6 chữ số.");

                return View(
                    "ChangeDevice",
                    new AdminMfaChangeDeviceViewModel());
            }

            var oldProtectedSecret = user.MfaSecretProtected;

            string oldSecret;

            try
            {
                oldSecret = _totpService.UnprotectSecret(
                    oldProtectedSecret);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể giải mã Secret MFA khi đổi thiết bị. UserId: {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể xác thực thiết bị hiện tại. Vui lòng liên hệ quản trị hệ thống.");

                return View(
                    "ChangeDevice",
                    new AdminMfaChangeDeviceViewModel());
            }

            if (!_totpService.TryVerifyCode(
                    oldSecret,
                    currentCode,
                    out var oldMatchedTimeStep))
            {
                _loginAttemptService.RegisterFailedAttempt(changeOldOtpKey);
                ModelState.AddModelError(
                    "CurrentCode",
                    "Mã OTP thiết bị hiện tại không chính xác hoặc đã hết hạn.");

                return View(
                    "ChangeDevice",
                    new AdminMfaChangeDeviceViewModel());
            }

            // Tiêu thụ OTP cũ và lưu Secret mới trong cùng transaction.
            // Nếu lưu Secret mới thất bại, việc tiêu thụ OTP cũng rollback.
            var now = DateTime.UtcNow;
            var newSecret = _totpService.GenerateSecret();
            var newProtectedSecret = _totpService.ProtectSecret(newSecret);

            await using (var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken))
            {
                var consumedRows = await _context.Users
                    .Where(x =>
                        x.Id == user.Id &&
                        x.IsActive &&
                        x.IsMfaEnabled &&
                        x.MfaSecretProtected == oldProtectedSecret &&
                        (x.Role == "Admin" || x.Role == "Staff") &&
                        (x.Status == null ||
                         (x.Status != "Locked" && x.Status != "Deleted")) &&
                        (x.MfaLastUsedTimeStep == null ||
                         x.MfaLastUsedTimeStep < oldMatchedTimeStep))
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.MfaLastUsedTimeStep, (long?)oldMatchedTimeStep)
                        .SetProperty(x => x.UpdatedAt, now),
                        cancellationToken);

                if (consumedRows != 1)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    ModelState.AddModelError(
                        "CurrentCode",
                        "Mã OTP đã được sử dụng hoặc không còn hợp lệ. Hãy chờ mã mới.");

                    return View("ChangeDevice", new AdminMfaChangeDeviceViewModel());
                }

                // ExecuteUpdate không đồng bộ entity đang tracking.
                user.MfaLastUsedTimeStep = oldMatchedTimeStep;
                user.MfaPendingSecretProtected = newProtectedSecret;
                user.MfaPendingExpiresAt = now.AddMinutes(PendingSecretLifetimeMinutes);
                user.UpdatedAt = now;
                user.UpdatedBy = user.Id;

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            _loginAttemptService.Reset(changeOldOtpKey);

            _logger.LogInformation(
                "Đã bắt đầu quy trình đổi thiết bị MFA. UserId: {UserId}, Role: {Role}",
                user.Id,
                user.Role);

            return View(
                "ChangeDevice",
                BuildChangeDeviceViewModel(user, newSecret));
        }

        // =========================================================
        // CHANGE DEVICE - CONFIRM
        // POST: /AdminMfa/ConfirmChangeDevice
        // XÁC NHẬN OTP THIẾT BỊ MỚI
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmChangeDevice(
            string? code,
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(
                cancellationToken);

            if (user == null)
                return NotFound();

            if (!user.IsMfaEnabled ||
                string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                TempData["Error"] =
                    "Trạng thái MFA không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            var changeNewOtpKey = BuildAttemptKey("mfa:change-new-otp", user.Id);

            if (IsAttemptLocked(changeNewOtpKey))
            {
                ModelState.AddModelError("Code", GetLockoutMessage(changeNewOtpKey));
                return await ReloadChangeDeviceViewAsync(user, cancellationToken);
            }

            var now = DateTime.UtcNow;

            if (string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) ||
                !user.MfaPendingExpiresAt.HasValue ||
                user.MfaPendingExpiresAt.Value <= now)
            {
                user.MfaPendingSecretProtected = null;
                user.MfaPendingExpiresAt = null;

                await _context.SaveChangesAsync(
                    cancellationToken);

                TempData["Error"] =
                    "Phiên đổi thiết bị đã hết hạn. Vui lòng thực hiện lại.";

                return RedirectToAction(nameof(ChangeDevice));
            }

            if (!IsValidOtpFormat(code))
            {
                _loginAttemptService.RegisterFailedAttempt(changeNewOtpKey);
                ModelState.AddModelError(
                    "Code",
                    "Mã OTP thiết bị mới phải gồm đúng 6 chữ số. " +
                    GetRemainingAttemptsMessage(changeNewOtpKey));

                return await ReloadChangeDeviceViewAsync(
                    user,
                    cancellationToken);
            }

            var oldProtectedSecret = user.MfaSecretProtected;
            var pendingProtectedSecret =
                user.MfaPendingSecretProtected;

            var pendingExpiresAt = user.MfaPendingExpiresAt;

            string newSecret;

            try
            {
                newSecret = _totpService.UnprotectSecret(
                    pendingProtectedSecret);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể giải mã Secret thiết bị mới. UserId: {UserId}",
                    user.Id);

                user.MfaPendingSecretProtected = null;
                user.MfaPendingExpiresAt = null;

                await _context.SaveChangesAsync(
                    cancellationToken);

                TempData["Error"] =
                    "Không thể xác nhận thiết bị mới. Vui lòng thực hiện lại.";

                return RedirectToAction(nameof(ChangeDevice));
            }

            if (!_totpService.TryVerifyCode(
                    newSecret,
                    code,
                    out var newMatchedTimeStep))
            {
                _loginAttemptService.RegisterFailedAttempt(changeNewOtpKey);
                ModelState.AddModelError(
                    "Code",
                    "Mã OTP thiết bị mới không chính xác hoặc đã hết hạn.");

                return await ReloadChangeDeviceViewAsync(
                    user,
                    cancellationToken);
            }

            // Chỉ thay Secret chính khi tất cả điều kiện vẫn còn đúng.
            // OTP thiết bị mới thuộc Secret mới nên time-step được
            // thiết lập lại theo Secret mới.
            var affectedRows = await _context.Users
                .Where(x =>
                    x.Id == user.Id &&
                    x.IsActive &&
                    x.IsMfaEnabled &&
                    x.MfaSecretProtected == oldProtectedSecret &&
                    x.MfaPendingSecretProtected == pendingProtectedSecret &&
                    x.MfaPendingExpiresAt == pendingExpiresAt &&
                    x.MfaPendingExpiresAt.HasValue &&
                    x.MfaPendingExpiresAt.Value > now &&
                    (x.Role == "Admin" || x.Role == "Staff") &&
                    (x.Status == null ||
                     (x.Status != "Locked" && x.Status != "Deleted")))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        x => x.MfaSecretProtected,
                        pendingProtectedSecret)
                    .SetProperty(
                        x => x.MfaPendingSecretProtected,
                        (string?)null)
                    .SetProperty(
                        x => x.MfaPendingExpiresAt,
                        (DateTime?)null)
                    .SetProperty(
                        x => x.MfaLastUsedTimeStep,
                        (long?)newMatchedTimeStep)
                    .SetProperty(
                        x => x.UpdatedAt,
                        now)
                    .SetProperty(
                        x => x.UpdatedBy,
                        user.Id),
                    cancellationToken);

            if (affectedRows != 1)
            {
                TempData["Error"] =
                    "Không thể đổi thiết bị. Trạng thái MFA đã thay đổi. Vui lòng thực hiện lại.";

                return RedirectToAction(nameof(Index));
            }

            // Đồng bộ entity đang được tracking trong DbContext.
            user.MfaSecretProtected = pendingProtectedSecret;
            user.MfaPendingSecretProtected = null;
            user.MfaPendingExpiresAt = null;
            user.MfaLastUsedTimeStep = newMatchedTimeStep;
            user.UpdatedAt = now;
            user.UpdatedBy = user.Id;

            _loginAttemptService.Reset(changeNewOtpKey);

            _logger.LogInformation(
                "Đã đổi thiết bị Authenticator thành công. UserId: {UserId}, Role: {Role}",
                user.Id,
                user.Role);

            TempData["Success"] =
                "Đổi thiết bị Authenticator thành công. Thiết bị cũ đã bị vô hiệu hóa.";

            return RedirectToAction(nameof(Index));
        }


        // =========================================================
        // RECOVERY CODES - GET
        // GET: /AdminMfa/RecoveryCodes
        // Chỉ hiển thị số lượng mã còn sử dụng, không đọc mã bản rõ.
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> RecoveryCodes(
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(cancellationToken);

            if (user == null)
                return NotFound();

            if (!user.IsMfaEnabled ||
                string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                TempData["Error"] =
                    "Bạn cần kích hoạt MFA trước khi quản lý mã khôi phục.";

                return RedirectToAction(nameof(Index));
            }

            var model = new AdminMfaRecoveryCodesViewModel
            {
                RemainingCount = await _recoveryCodeService
                    .GetRemainingCountAsync(user.Id, cancellationToken)
            };

            return View(model);
        }

        // =========================================================
        // RECOVERY CODES - GENERATE
        // POST: /AdminMfa/GenerateRecoveryCodes
        // Xác thực mật khẩu + OTP hiện tại, sau đó tạo bộ mã mới.
        // Mã bản rõ chỉ trả về trực tiếp trong response này.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateRecoveryCodes(
            string? password,
            string? code,
            CancellationToken cancellationToken)
        {
            SetNoCacheHeaders();

            var user = await GetCurrentAdminOrStaffAsync(cancellationToken);

            if (user == null)
                return NotFound();

            if (!user.IsMfaEnabled ||
                string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                TempData["Error"] =
                    "Trạng thái MFA không hợp lệ. Vui lòng kiểm tra lại tài khoản.";

                return RedirectToAction(nameof(Index));
            }

            var passwordKey = BuildAttemptKey("mfa:recovery-password", user.Id);
            var otpKey = BuildAttemptKey("mfa:recovery-otp", user.Id);

            var model = new AdminMfaRecoveryCodesViewModel
            {
                RemainingCount = await _recoveryCodeService
                    .GetRemainingCountAsync(user.Id, cancellationToken)
            };

            if (IsAttemptLocked(passwordKey))
            {
                ModelState.AddModelError("Password", GetLockoutMessage(passwordKey));
                return View(nameof(RecoveryCodes), model);
            }

            if (IsAttemptLocked(otpKey))
            {
                ModelState.AddModelError("Code", GetLockoutMessage(otpKey));
                return View(nameof(RecoveryCodes), model);
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError(
                    "Password",
                    "Vui lòng nhập mật khẩu hiện tại.");
                return View(nameof(RecoveryCodes), model);
            }

            if (password.Length > 256)
            {
                ModelState.AddModelError(
                    "Password",
                    "Mật khẩu không được vượt quá 256 ký tự.");
                return View(nameof(RecoveryCodes), model);
            }

            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tài khoản chưa có mật khẩu hợp lệ. Vui lòng liên hệ quản trị hệ thống.");
                return View(nameof(RecoveryCodes), model);
            }

            if (!IsValidOtpFormat(code))
            {
                _loginAttemptService.RegisterFailedAttempt(otpKey);
                ModelState.AddModelError(
                    "Code",
                    "Mã OTP phải gồm đúng 6 chữ số. " +
                    GetRemainingAttemptsMessage(otpKey));
                return View(nameof(RecoveryCodes), model);
            }

            bool passwordValid;

            try
            {
                passwordValid = BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xác thực mật khẩu khi tạo Recovery Codes. UserId: {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể xác thực mật khẩu lúc này.");

                return View(nameof(RecoveryCodes), model);
            }

            if (!passwordValid)
            {
                _loginAttemptService.RegisterFailedAttempt(passwordKey);
                ModelState.AddModelError(
                    "Password",
                    "Mật khẩu hiện tại không chính xác. " +
                    GetRemainingAttemptsMessage(passwordKey));

                return View(nameof(RecoveryCodes), model);
            }

            _loginAttemptService.Reset(passwordKey);

            string currentSecret;

            try
            {
                currentSecret = _totpService.UnprotectSecret(user.MfaSecretProtected);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể giải mã Secret MFA khi tạo Recovery Codes. UserId: {UserId}",
                    user.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể xác thực MFA. Vui lòng liên hệ quản trị hệ thống.");

                return View(nameof(RecoveryCodes), model);
            }

            if (!_totpService.TryVerifyCode(
                currentSecret, code, out var matchedTimeStep))
            {
                _loginAttemptService.RegisterFailedAttempt(otpKey);
                ModelState.AddModelError(
                    "Code",
                    "Mã OTP không chính xác hoặc đã hết hạn. " +
                    GetRemainingAttemptsMessage(otpKey));

                return View(nameof(RecoveryCodes), model);
            }

            // Tiêu thụ OTP trước khi thay bộ Recovery Codes.
            // Nếu tạo mã lỗi, người dùng có thể thử lại bằng OTP kế tiếp.
            var now = DateTime.UtcNow;

            var consumedRows = await _context.Users
                .Where(x =>
                    x.Id == user.Id &&
                    x.IsActive &&
                    x.IsMfaEnabled &&
                    x.MfaSecretProtected == user.MfaSecretProtected &&
                    (x.Role == "Admin" || x.Role == "Staff") &&
                    (x.Status == null ||
                     (x.Status != "Locked" && x.Status != "Deleted")) &&
                    (x.MfaLastUsedTimeStep == null ||
                     x.MfaLastUsedTimeStep < matchedTimeStep))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.MfaLastUsedTimeStep, (long?)matchedTimeStep)
                    .SetProperty(x => x.UpdatedAt, now),
                    cancellationToken);

            if (consumedRows != 1)
            {
                _loginAttemptService.RegisterFailedAttempt(otpKey);
                ModelState.AddModelError(
                    "Code",
                    "Mã OTP đã được sử dụng hoặc không còn hợp lệ. Hãy chờ mã mới.");

                return View(nameof(RecoveryCodes), model);
            }

            // Đồng bộ entity tracking; GenerateAsync dùng cùng DbContext scoped.
            user.MfaLastUsedTimeStep = matchedTimeStep;
            user.UpdatedAt = now;

            try
            {
                var generatedCodes = await _recoveryCodeService.GenerateAsync(
                    user.Id, cancellationToken);

                _loginAttemptService.Reset(otpKey);

                model.RemainingCount = generatedCodes.Count;
                model.GeneratedCodes = generatedCodes;
                model.CodesGenerated = true;

                _logger.LogInformation(
                    "Đã tạo bộ Recovery Codes mới cho tài khoản. UserId: {UserId}, Count: {Count}",
                    user.Id,
                    generatedCodes.Count);

                return View(nameof(RecoveryCodes), model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể tạo Recovery Codes. UserId: {UserId}",
                    user.Id);

                model.RemainingCount = await _recoveryCodeService
                    .GetRemainingCountAsync(user.Id, cancellationToken);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể tạo mã khôi phục lúc này. OTP vừa nhập đã được sử dụng; vui lòng chờ mã OTP tiếp theo rồi thử lại.");

                return View(nameof(RecoveryCodes), model);
            }
        }

        // =========================================================
        // HELPER - LẤY TÀI KHOẢN ADMIN / STAFF HIỆN TẠI
        // =========================================================

        private async Task<User?> GetCurrentAdminOrStaffAsync(
            CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
                return null;

            var user = await _context.Users
                .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken);

            if (user == null ||
                !IsAdminOrStaffRole(user.Role) ||
                !user.IsActive ||
                IsBlockedStatus(user.Status))
            {
                return null;
            }

            return user;
        }

        // =========================================================
        // HELPER - TẠO VIEW MODEL QR ĐĂNG KÝ MFA
        // =========================================================

        private AdminMfaSetupViewModel BuildSetupViewModel(
            User user,
            string secret)
        {
            var accountName =
                string.IsNullOrWhiteSpace(user.Email)
                    ? user.Id
                    : user.Email;

            var otpAuthUri = _totpService.GenerateOtpAuthUri(
                accountName,
                secret);

            using var generator = new QRCodeGenerator();

            using var qrData = generator.CreateQrCode(
                otpAuthUri,
                QRCodeGenerator.ECCLevel.Q);

            var qrCode = new PngByteQRCode(qrData);
            var qrBytes = qrCode.GetGraphic(8);

            return new AdminMfaSetupViewModel
            {
                Secret = secret,
                QrCodeBase64 = Convert.ToBase64String(qrBytes),
                ExpiresAt = user.MfaPendingExpiresAt
            };
        }

        // =========================================================
        // HELPER - TẠO VIEW MODEL QR ĐỔI THIẾT BỊ
        // =========================================================

        private AdminMfaChangeDeviceViewModel BuildChangeDeviceViewModel(
            User user,
            string secret)
        {
            var accountName =
                string.IsNullOrWhiteSpace(user.Email)
                    ? user.Id
                    : user.Email;

            var otpAuthUri = _totpService.GenerateOtpAuthUri(
                accountName,
                secret);

            using var generator = new QRCodeGenerator();

            using var qrData = generator.CreateQrCode(
                otpAuthUri,
                QRCodeGenerator.ECCLevel.Q);

            var qrCode = new PngByteQRCode(qrData);
            var qrBytes = qrCode.GetGraphic(8);

            return new AdminMfaChangeDeviceViewModel
            {
                Secret = secret,
                QrCodeBase64 = Convert.ToBase64String(qrBytes),
                ExpiresAt = user.MfaPendingExpiresAt,
                ExpiresAtLocal = user.MfaPendingExpiresAt.HasValue
                    ? ConvertUtcToVietnamTime(
                        user.MfaPendingExpiresAt.Value)
                    : null,
                IsAwaitingNewDeviceConfirmation = true
            };
        }

        // =========================================================
        // HELPER - TẢI LẠI QR KHI OTP MỚI KHÔNG HỢP LỆ
        // =========================================================

        private async Task<IActionResult> ReloadChangeDeviceViewAsync(
            User user,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(
                    user.MfaPendingSecretProtected) ||
                !user.MfaPendingExpiresAt.HasValue ||
                user.MfaPendingExpiresAt.Value <= DateTime.UtcNow)
            {
                TempData["Error"] =
                    "Phiên đổi thiết bị đã hết hạn. Vui lòng thực hiện lại.";

                return RedirectToAction(nameof(ChangeDevice));
            }

            try
            {
                var secret = _totpService.UnprotectSecret(
                    user.MfaPendingSecretProtected);

                return View(
                    "ChangeDevice",
                    BuildChangeDeviceViewModel(user, secret));
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể tải lại QR đổi thiết bị MFA. UserId: {UserId}",
                    user.Id);

                user.MfaPendingSecretProtected = null;
                user.MfaPendingExpiresAt = null;

                await _context.SaveChangesAsync(
                    cancellationToken);

                TempData["Error"] =
                    "Không thể tiếp tục đổi thiết bị. Vui lòng thực hiện lại.";

                return RedirectToAction(nameof(ChangeDevice));
            }
        }

        // =========================================================
        // HELPER - GIỚI HẠN SỐ LẦN THỬ MFA
        // =========================================================

        private static string BuildAttemptKey(string purpose, string userId)
            => $"{purpose}:{userId}";

        private bool IsAttemptLocked(string key)
            => _loginAttemptService.IsLocked(key);

        private string GetLockoutMessage(string key)
        {
            var lockoutEnd = _loginAttemptService.GetLockoutEnd(key);

            if (!lockoutEnd.HasValue)
                return "Bạn đã thử quá nhiều lần. Vui lòng thử lại sau.";

            var remaining = lockoutEnd.Value - DateTime.UtcNow;
            var seconds = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));

            return $"Bạn đã thử quá nhiều lần. Vui lòng thử lại sau khoảng {seconds} giây.";
        }

        private string GetRemainingAttemptsMessage(string key)
        {
            var lockoutEnd = _loginAttemptService.GetLockoutEnd(key);

            if (lockoutEnd.HasValue)
                return GetLockoutMessage(key);

            var failedCount = _loginAttemptService.GetFailedCount(key);
            var remaining = Math.Max(0, 5 - failedCount);

            return remaining > 0
                ? $"Bạn còn {remaining} lần thử."
                : GetLockoutMessage(key);
        }

        private static bool IsAdminOrStaffRole(string? role)
            => string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "Staff", StringComparison.OrdinalIgnoreCase);

        private static bool IsBlockedStatus(string? status)
            => string.Equals(status, "Locked", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(status, "Deleted", StringComparison.OrdinalIgnoreCase);

        // =========================================================
        // HELPER - KIỂM TRA ĐỊNH DẠNG OTP
        // =========================================================

        private static bool IsValidOtpFormat(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return false;

            code = code.Trim();

            return code.Length == 6 &&
                   code.All(c => c >= '0' && c <= '9');
        }

        // =========================================================
        // HELPER - CHUYỂN UTC SANG GIỜ VIỆT NAM
        // =========================================================

        private static DateTime ConvertUtcToVietnamTime(
            DateTime utcTime)
        {
            var normalizedUtc = DateTime.SpecifyKind(
                utcTime,
                DateTimeKind.Utc);

            var vietnamTimeZone =
                TimeZoneInfo.FindSystemTimeZoneById(
                    "SE Asia Standard Time");

            return TimeZoneInfo.ConvertTimeFromUtc(
                normalizedUtc,
                vietnamTimeZone);
        }

        // =========================================================
        // HELPER - CHỐNG CACHE TRANG MFA
        // =========================================================

        private void SetNoCacheHeaders()
        {
            Response.Headers.CacheControl =
                "no-store, no-cache, must-revalidate, max-age=0";

            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";
        }
    }

    // =============================================================
    // VIEW MODELS
    // =============================================================

    public class AdminMfaIndexViewModel
    {
        public bool IsMfaEnabled { get; set; }

        // Thời gian UTC lưu trong database.
        public DateTime? MfaEnabledAt { get; set; }

        // Thời gian Việt Nam dùng để hiển thị.
        public DateTime? MfaEnabledAtLocal { get; set; }

        public int RemainingRecoveryCodes { get; set; }
    }

    public class AdminMfaRecoveryCodesViewModel
    {
        public int RemainingCount { get; set; }

        public bool CodesGenerated { get; set; }

        // Chỉ tồn tại trong response tạo mã; không lưu vào DB/TempData.
        public IReadOnlyList<string> GeneratedCodes { get; set; }
            = Array.Empty<string>();
    }

    public class AdminMfaSetupViewModel
    {
        public string? Secret { get; set; }

        public string? QrCodeBase64 { get; set; }

        public DateTime? ExpiresAt { get; set; }
    }

    public class AdminMfaChangeDeviceViewModel
    {
        public string? Password { get; set; }

        public string? CurrentCode { get; set; }

        public string? Code { get; set; }

        public string? Secret { get; set; }

        public string? QrCodeBase64 { get; set; }

        public DateTime? ExpiresAt { get; set; }

        public DateTime? ExpiresAtLocal { get; set; }

        public bool IsAwaitingNewDeviceConfirmation { get; set; }
    }
}
