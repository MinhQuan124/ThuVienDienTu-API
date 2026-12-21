
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services.Security;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [Authorize(AuthenticationSchemes = "MfaPendingCookie")]
    public class AdminMfaLoginController : Controller
    {
        private const string MfaPendingCookie = "MfaPendingCookie";
        private const int MaxFailedAttempts = 5;

        private readonly AppDbContext _context;
        private readonly TotpService _totpService;
        private readonly ILoginAttemptService _loginAttemptService;
        private readonly IAdminLoginLogService _adminLoginLogService;
        private readonly IMfaRecoveryCodeService _recoveryCodeService;

        public AdminMfaLoginController(
            AppDbContext context,
            TotpService totpService,
            ILoginAttemptService loginAttemptService,
            IAdminLoginLogService adminLoginLogService,
            IMfaRecoveryCodeService recoveryCodeService)
        {
            _context = context;
            _totpService = totpService;
            _loginAttemptService = loginAttemptService;
            _adminLoginLogService = adminLoginLogService;
            _recoveryCodeService = recoveryCodeService;
        }

        // =========================================================
        // GET: /AdminMfaLogin/Verify
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Verify(string? method = null)
        {
            var user = await GetPendingUserAsync();

            if (user == null)
                return await CancelPendingLoginAsync();

            ViewData["Email"] = user.Email;
            ViewData["UseRecoveryCode"] =
                string.Equals(method, "recovery", StringComparison.OrdinalIgnoreCase);

            var mfaKey = BuildMfaKey(user.Email);
            if (_loginAttemptService.IsLocked(mfaKey))
                SetLockoutMessage(mfaKey);

            return View();
        }

        // =========================================================
        // POST: /AdminMfaLogin/Verify
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify(
            string? code,
            string? recoveryCode,
            string? method)
        {
            var user = await GetPendingUserAsync();
            if (user == null)
                return await CancelPendingLoginAsync();

            var ip = GetClientIp();
            var userAgent = Request.Headers.UserAgent.ToString();
            var loginKey = BuildLoginKey(user.Email, ip);
            var mfaKey = $"{loginKey}|MFA";

            ViewData["Email"] = user.Email;
            var useRecoveryCode =
                string.Equals(method, "recovery", StringComparison.OrdinalIgnoreCase);
            ViewData["UseRecoveryCode"] = useRecoveryCode;

            if (_loginAttemptService.IsLocked(mfaKey))
            {
                await _adminLoginLogService.LogLockedAsync(
                    user.Email ?? string.Empty, ip, userAgent);
                SetLockoutMessage(mfaKey);
                return View();
            }

            if (useRecoveryCode)
            {
                recoveryCode = recoveryCode?.Trim().ToUpperInvariant() ?? string.Empty;

                if (recoveryCode.Length != 19 ||
                    recoveryCode.Where(c => c != '-').Any(c =>
                        !(c >= 'A' && c <= 'H') &&
                        !(c >= 'J' && c <= 'N') &&
                        !(c >= 'P' && c <= 'Z') &&
                        !(c >= '2' && c <= '9')) ||
                    recoveryCode.Where(c => c == '-').Count() != 3)
                {
                    SetFailedOtpMessage(mfaKey, "Mã khôi phục không đúng định dạng.");
                    return View();
                }

                var used = await _recoveryCodeService.TryUseCodeAsync(user.Id, recoveryCode);
                if (!used)
                {
                    await _adminLoginLogService.LogFailedAsync(
                        user.Email ?? string.Empty, ip, userAgent,
                        "Sai mã khôi phục MFA hoặc mã đã được sử dụng");

                    SetFailedOtpMessage(
                        mfaKey,
                        "Mã khôi phục không đúng, đã được sử dụng hoặc không còn hiệu lực.");
                    return View();
                }

                var refreshedUser = await GetPendingUserAsync();
                if (refreshedUser == null)
                    return await CancelPendingLoginAsync();

                return await CompleteMfaLoginAsync(
                    refreshedUser, loginKey, mfaKey, ip, userAgent);
            }

            code = code?.Trim() ?? string.Empty;
            if (code.Length != 6 || code.Any(c => c < '0' || c > '9'))
            {
                SetFailedOtpMessage(mfaKey, "Mã xác thực phải gồm đúng 6 chữ số.");
                return View();
            }

            if (string.IsNullOrWhiteSpace(user.MfaSecretProtected))
            {
                await HttpContext.SignOutAsync(MfaPendingCookie);
                TempData["Error"] =
                    "Không tìm thấy cấu hình MFA hợp lệ. Vui lòng đăng nhập lại.";
                return RedirectToAction("Login", "Admin");
            }

            string secret;
            try
            {
                secret = _totpService.UnprotectSecret(user.MfaSecretProtected);
            }
            catch (CryptographicException)
            {
                await HttpContext.SignOutAsync(MfaPendingCookie);
                TempData["Error"] =
                    "Không thể xác thực cấu hình MFA. Vui lòng liên hệ quản trị hệ thống.";
                return RedirectToAction("Login", "Admin");
            }
            catch (ArgumentException)
            {
                await HttpContext.SignOutAsync(MfaPendingCookie);
                TempData["Error"] =
                    "Cấu hình MFA không hợp lệ. Vui lòng liên hệ quản trị hệ thống.";
                return RedirectToAction("Login", "Admin");
            }

            if (!_totpService.TryVerifyCode(secret, code, out var matchedTimeStep))
            {
                await _adminLoginLogService.LogFailedAsync(
                    user.Email ?? string.Empty, ip, userAgent, "Sai mã xác thực MFA");
                SetFailedOtpMessage(mfaKey, "Mã xác thực không đúng hoặc đã hết hạn.");
                return View();
            }

            var protectedSecret = user.MfaSecretProtected;
            var updatedRows = await _context.Users
                .Where(x =>
                    x.Id == user.Id &&
                    x.IsActive &&
                    x.IsMfaEnabled &&
                    x.MfaSecretProtected == protectedSecret &&
                    (x.Role == "Admin" || x.Role == "Staff") &&
                    (x.MfaLastUsedTimeStep == null ||
                     x.MfaLastUsedTimeStep < matchedTimeStep))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.MfaLastUsedTimeStep, matchedTimeStep));

            if (updatedRows != 1)
            {
                await _adminLoginLogService.LogFailedAsync(
                    user.Email ?? string.Empty, ip, userAgent,
                    "OTP đã được sử dụng hoặc trạng thái MFA đã thay đổi");
                SetFailedOtpMessage(
                    mfaKey,
                    "Mã xác thực đã được sử dụng hoặc không còn hợp lệ. Vui lòng nhập mã mới.");
                return View();
            }

            return await CompleteMfaLoginAsync(
                user, loginKey, mfaKey, ip, userAgent);
        }

        // Hoàn tất đăng nhập sau khi OTP hoặc mã khôi phục hợp lệ.

        private async Task<IActionResult> CompleteMfaLoginAsync(
            User user,
            string loginKey,
            string mfaKey,
            string ip,
            string userAgent)
        {
            // Xóa số lần đăng nhập sai sau khi MFA thành công.
            _loginAttemptService.Reset(loginKey);
            _loginAttemptService.Reset(mfaKey);

            // Cập nhật thông tin đăng nhập gần nhất.
            user.LastLoginAt = DateTime.UtcNow;
            user.LastLoginIp = ip;
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Ghi nhận đăng nhập MFA thành công.
            await _adminLoginLogService.LogSuccessAsync(
                user.Email,
                ip,
                userAgent);

            // Tạo Claims cho tài khoản quản trị.
            var claims = new List<Claim>
    {
        new Claim(ClaimTypes.NameIdentifier, user.Id),
        new Claim(ClaimTypes.Name, user.Email ?? string.Empty),
        new Claim(ClaimTypes.Role, user.Role),
        new Claim("FullName", user.FullName ?? string.Empty)
    };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            // Lấy lựa chọn Ghi nhớ đăng nhập từ Cookie MFA tạm.
            var rememberMeClaim = User.FindFirst("RememberMe")?.Value;

            var rememberMe =
                bool.TryParse(rememberMeClaim, out var remember) && remember;

            // Thống nhất thời hạn với đăng nhập thông thường.
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = rememberMe,

                ExpiresUtc = rememberMe
                    ? DateTimeOffset.UtcNow.AddDays(7)
                    : DateTimeOffset.UtcNow.AddHours(8),

                AllowRefresh = true
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                authProperties);

            // Xóa Cookie xác thực MFA tạm sau khi đăng nhập hoàn tất.
            await HttpContext.SignOutAsync(MfaPendingCookie);

            return RedirectToAction("Index", "Dashboard");
        }


        // =========================================================
        // HIỂN THỊ SỐ LẦN THỬ CÒN LẠI
        // =========================================================

        private void SetFailedOtpMessage(
            string key,
            string errorMessage)
        {
            var failedCount =
                _loginAttemptService.RegisterFailedAttempt(key);

            if (_loginAttemptService.IsLocked(key))
            {
                SetLockoutMessage(key);
                return;
            }

            var remaining = Math.Max(
                0,
                MaxFailedAttempts - failedCount);

            ViewData["Error"] = errorMessage;
            ViewData["RemainingAttempts"] = remaining;

            ViewData["Warning"] =
                $"Bạn đã nhập sai {failedCount}/{MaxFailedAttempts} lần. " +
                $"Còn {remaining} lần thử trước khi tài khoản bị tạm khóa 15 phút.";
        }

        // =========================================================
        // THÔNG BÁO THỜI GIAN BỊ KHÓA
        // =========================================================

        private void SetLockoutMessage(string key)
        {
            var lockoutEnd = _loginAttemptService.GetLockoutEnd(key);

            if (!lockoutEnd.HasValue)
            {
                ViewData["IsLocked"] = true;
                ViewData["Error"] = "Tài khoản đang bị khóa.";
                ViewData["Warning"] = "Vui lòng thử lại sau.";
                return;
            }

            // LoginAttemptService lưu thời gian khóa theo UTC.
            var unlockUtc = DateTime.SpecifyKind(
                lockoutEnd.Value,
                DateTimeKind.Utc
            );

            var nowUtc = DateTime.UtcNow;

            var remainingTime = unlockUtc - nowUtc;

            if (remainingTime < TimeSpan.Zero)
                remainingTime = TimeSpan.Zero;

            var unlockLocal = unlockUtc.ToLocalTime();

            ViewData["IsLocked"] = true;

            ViewData["LockoutEnd"] =
                unlockLocal.ToString("HH:mm:ss dd/MM/yyyy");

            var totalSeconds = Math.Ceiling(
                remainingTime.TotalSeconds
            );

            var minutes = (int)(totalSeconds / 60);
            var seconds = (int)(totalSeconds % 60);

            ViewData["Warning"] =
                $"Bạn có thể thử lại sau {unlockLocal:HH:mm:ss dd/MM/yyyy}. " +
                $"Thời gian còn lại: {minutes} phút {seconds} giây.";

            ViewData["Error"] =
                "Bạn đã nhập sai mã xác thực quá 5 lần. Tài khoản tạm thời bị khóa.";
        }
        // =========================================================
        // LẤY TÀI KHOẢN TỪ COOKIE TẠM
        // =========================================================

        private async Task<User?> GetPendingUserAsync()
        {
            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
                return null;

            return await _context.Users
                .FirstOrDefaultAsync(x =>
                    x.Id == userId &&
                    x.IsActive &&
                    x.IsMfaEnabled &&
                    !string.IsNullOrWhiteSpace(x.MfaSecretProtected) &&
                    (x.Role == "Admin" || x.Role == "Staff"));
        }

        // =========================================================
        // TẠO LOGIN KEY
        // =========================================================

        private string GetClientIp()
        {
            return HttpContext.Connection.RemoteIpAddress?.ToString()
                   ?? "Unknown";
        }

        private string BuildLoginKey(string? email, string ip)
        {
            var normalizedEmail =
                (email ?? string.Empty).Trim().ToLowerInvariant();

            return $"{ip}|{normalizedEmail}";
        }

        private string BuildMfaKey(string? email)
        {
            return $"{BuildLoginKey(email, GetClientIp())}|MFA";
        }

        // =========================================================
        // HỦY ĐĂNG NHẬP TẠM
        // =========================================================

        private async Task<IActionResult> CancelPendingLoginAsync()
        {
            await HttpContext.SignOutAsync(MfaPendingCookie);

            TempData["Error"] =
                "Phiên xác thực đã hết hạn hoặc tài khoản không còn đủ điều kiện đăng nhập. Vui lòng đăng nhập lại.";

            return RedirectToAction("Login", "Admin");
        }
    }
}
