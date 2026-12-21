
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Services.Security;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class AdminController : StaffBaseController
    {
        private const string MfaPendingCookie = "MfaPendingCookie";

        private readonly AppDbContext _context;
        private readonly ILoginAttemptService _loginAttemptService;
        private readonly IAdminLoginLogService _adminLoginLogService;
        private readonly IActivityLogService _activityLogService;
        private readonly CaptchaService _captchaService;

        public AdminController(
          AppDbContext context,
          ILoginAttemptService loginAttemptService,
          IAdminLoginLogService adminLoginLogService,
          IActivityLogService activityLogService,
          CaptchaService captchaService)
        {
            _context = context;
            _loginAttemptService = loginAttemptService;
            _adminLoginLogService = adminLoginLogService;
            _activityLogService = activityLogService;
            _captchaService = captchaService;
        }

        // =========================================================
        // LOGIN - GET
        // =========================================================

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login()
        {
            TempData.Remove("Success");

            if (User.Identity?.IsAuthenticated == true)
            {
                var role = User.FindFirstValue(ClaimTypes.Role);

                if (role == "Admin" || role == "Staff")
                {
                    return RedirectToAction("Index", "Dashboard");
                }
            }

            return View();
        }

        // =========================================================
        // CAPTCHA - TẠO MÃ XÁC THỰC
        // =========================================================

        [AllowAnonymous]
        [HttpGet]
        [ResponseCache(
            NoStore = true,
            Location = ResponseCacheLocation.None)]
        public IActionResult NewCaptcha()
        {
            var captcha = _captchaService.CreateCaptcha();

            var imageData =
                "data:image/png;base64," +
                Convert.ToBase64String(captcha.Image);

            Response.Headers.CacheControl =
                "no-store, no-cache, must-revalidate";

            Response.Headers.Pragma = "no-cache";
            Response.Headers.Expires = "0";

            return Json(new
            {
                id = captcha.Id,
                image = imageData
            });
        }

        // =========================================================
        // LOGIN - POST
        // =========================================================


        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string? email,
            string? password,
            bool rememberMe,
            string? captchaId,
            string? captchaAnswer)
        {
            email = email?.Trim() ?? string.Empty;

            var normalizedEmail = email.ToLowerInvariant();

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString()
                     ?? "Unknown";

            var userAgent = Request.Headers.UserAgent.ToString();

            var loginKey = $"{ip}|{normalizedEmail}";

            // Giữ lại dữ liệu khi trả về trang đăng nhập.
            ViewData["Email"] = email;
            ViewData["RememberMe"] = rememberMe;

            // =========================================================
            // 1. KIỂM TRA TRẠNG THÁI KHÓA ĐĂNG NHẬP
            // =========================================================

            if (_loginAttemptService.IsLocked(loginKey))
            {
                await _adminLoginLogService.LogLockedAsync(
                    email,
                    ip,
                    userAgent);

                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserName = email,

                        Action = "LoginLocked",
                        Module = "Authentication",
                        Description = "Tài khoản tiếp tục yêu cầu đăng nhập trong thời gian bị khóa.",

                        IsSuccess = false,
                        ErrorMessage = "Tài khoản đang trong thời gian khóa đăng nhập."
                    });

                var lockoutEnd =
                    _loginAttemptService.GetLockoutEnd(loginKey);

                ViewData["Error"] =
                    "Bạn đã nhập sai quá số lần cho phép. " +
                    "Vui lòng chờ hết thời gian khóa.";

                ViewData["LockoutEndUtc"] =
                    lockoutEnd?.ToUniversalTime().ToString("O");

                return View("Login");
            }

            // =========================================================
            // 2. XÁC THỰC CAPTCHA
            // =========================================================

            if (!_captchaService.ValidateCaptcha(captchaId, captchaAnswer))
            {
                ViewData["Error"] =
                    "Mã xác nhận không chính xác hoặc đã hết hạn. Vui lòng thử lại.";

                // CAPTCHA sai hoặc hết hạn:
                // - Không truy vấn tài khoản.
                // - Không kiểm tra mật khẩu.
                // - Không tăng số lần đăng nhập thất bại.
                // - Không ghi nhận là đăng nhập sai.

                return View("Login");
            }

            // =========================================================
            // 3. KIỂM TRA DỮ LIỆU ĐẦU VÀO
            // =========================================================

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewData["Error"] =
                    "Vui lòng nhập đầy đủ thông tin.";

                return View("Login");
            }

            // =========================================================
            // 4. TÌM TÀI KHOẢN
            // =========================================================

            var user = await _context.Users
                .FirstOrDefaultAsync(x =>
                    x.Email != null &&
                    x.Email.ToLower() == normalizedEmail);

            // =========================================================
            // 5. KIỂM TRA QUYỀN QUẢN TRỊ
            // =========================================================

            if (user == null ||
                (user.Role != "Admin" && user.Role != "Staff"))
            {
                _loginAttemptService.RegisterFailedAttempt(loginKey);

                await _adminLoginLogService.LogFailedAsync(
                    email,
                    ip,
                    userAgent,
                    "Sai email hoặc không có quyền truy cập quản trị");

                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserName = email,

                        Action = "LoginFailed",
                        Module = "Authentication",
                        Description = "Đăng nhập thất bại do email không tồn tại hoặc không có quyền truy cập quản trị.",

                        IsSuccess = false,
                        ErrorMessage = "Sai email hoặc không có quyền truy cập quản trị."
                    });

                ViewData["Error"] =
                    "Email hoặc mật khẩu không đúng.";

                // Kiểm tra xem lần sai này đã kích hoạt khóa chưa.
                if (_loginAttemptService.IsLocked(loginKey))
                {
                    var lockoutEnd =
                        _loginAttemptService.GetLockoutEnd(loginKey);

                    ViewData["LockoutEndUtc"] =
                        lockoutEnd?.ToUniversalTime().ToString("O");
                }

                return View("Login");
            }

            // =========================================================
            // 6. KIỂM TRA TÀI KHOẢN HOẠT ĐỘNG
            // =========================================================

            if (!user.IsActive)
            {
                await _adminLoginLogService.LogFailedAsync(
                    email,
                    ip,
                    userAgent,
                    "Tài khoản đã bị khóa");

                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = user.Id,
                        UserName = user.Email,
                        FullName = user.FullName,
                        UserRole = user.Role,

                        Action = "LoginFailed",
                        Module = "Authentication",
                        Description = "Tài khoản không thể đăng nhập do đã bị vô hiệu hóa.",

                        IsSuccess = false,
                        ErrorMessage = "Tài khoản đã bị khóa."
                    });

                ViewData["Error"] =
                    "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị hệ thống.";

                return View("Login");
            }

            // =========================================================
            // 7. KIỂM TRA MẬT KHẨU
            // =========================================================

            if (string.IsNullOrWhiteSpace(user.PasswordHash) ||
                !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                var failed =
                    _loginAttemptService.RegisterFailedAttempt(loginKey);

                await _adminLoginLogService.LogFailedAsync(
                    email,
                    ip,
                    userAgent,
                    "Sai mật khẩu");

                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = user.Id,
                        UserName = user.Email,
                        FullName = user.FullName,
                        UserRole = user.Role,

                        Action = "LoginFailed",
                        Module = "Authentication",
                        Description = "Đăng nhập thất bại do mật khẩu không chính xác.",

                        IsSuccess = false,
                        ErrorMessage = "Sai mật khẩu."
                    });

                if (_loginAttemptService.IsLocked(loginKey))
                {
                    var lockoutEnd =
                        _loginAttemptService.GetLockoutEnd(loginKey);

                    ViewData["Error"] =
                        "Bạn đã nhập sai quá số lần cho phép. " +
                        "Đăng nhập tạm thời bị khóa.";

                    ViewData["LockoutEndUtc"] =
                        lockoutEnd?.ToUniversalTime().ToString("O");
                }
                else
                {
                    ModelState.AddModelError(
                        "password",
                        $"Email hoặc mật khẩu không đúng. Còn {5 - failed} lần thử.");

                    ViewData["Error"] =
                        $"Email hoặc mật khẩu không đúng. Còn {5 - failed} lần thử.";
                }

                return View("Login");
            }

            // =========================================================
            // 8. NẾU BẬT MFA: CHƯA CẤP COOKIE QUẢN TRỊ
            // =========================================================

            if (user.IsMfaEnabled)
            {
                await HttpContext.SignOutAsync(MfaPendingCookie);

                var pendingClaims = new List<Claim>
        {
            new Claim(
                ClaimTypes.NameIdentifier,
                user.Id),

            new Claim(
                "RememberMe",
                rememberMe.ToString())
        };

                var pendingIdentity = new ClaimsIdentity(
                    pendingClaims,
                    MfaPendingCookie);

                var pendingPrincipal =
                    new ClaimsPrincipal(pendingIdentity);

                await HttpContext.SignInAsync(
                    MfaPendingCookie,
                    pendingPrincipal,
                    new AuthenticationProperties
                    {
                        IsPersistent = false,
                        ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5),
                        AllowRefresh = false
                    });

                // Chưa reset số lần sai.
                // Chưa cập nhật LastLoginAt.
                // Chưa ghi nhận đăng nhập thành công.
                // Chưa cấp Cookie quản trị.

                return RedirectToAction(
                    "Verify",
                    "AdminMfaLogin");
            }

            // =========================================================
            // 9. HOÀN TẤT ĐĂNG NHẬP NẾU KHÔNG BẬT MFA
            // =========================================================

            return await CompleteLoginAsync(
                user,
                rememberMe,
                loginKey,
                ip,
                userAgent);
        }


        // =========================================================
        // HOÀN TẤT ĐĂNG NHẬP SAU KHI XÁC THỰC ĐẦY ĐỦ
        // =========================================================


        internal async Task<IActionResult> CompleteLoginAsync(
            Models.User user,
            bool rememberMe,
            string loginKey,
            string ip,
            string userAgent)
        {
            // 1. Reset số lần đăng nhập thất bại.
            _loginAttemptService.Reset(loginKey);

            // 2. Cập nhật thông tin đăng nhập.
            user.LastLoginAt = DateTime.UtcNow;
            user.LastLoginIp = ip;
            user.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // 3. Ghi nhật ký đăng nhập thành công.
            await _adminLoginLogService.LogSuccessAsync(
                user.Email,
                ip,
                userAgent);

            // 4. Tạo Claims.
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

            // 5. Thiết lập thời hạn Cookie theo lựa chọn Ghi nhớ đăng nhập.
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = rememberMe,

                ExpiresUtc = rememberMe
                    ? DateTimeOffset.UtcNow.AddDays(7)
                    : DateTimeOffset.UtcNow.AddHours(8),

                AllowRefresh = true
            };

            // 6. Cấp Cookie quản trị sau khi xác thực thành công.
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                authProperties);

            // 7. Ghi nhật ký hoạt động.
            await _activityLogService.LogAsync(
                new ActivityLogRequest
                {
                    UserId = user.Id,
                    UserName = user.Email,
                    FullName = user.FullName,
                    UserRole = user.Role,

                    Action = "Login",
                    Module = "Authentication",
                    Description = "Cán bộ đăng nhập vào hệ thống quản trị thành công.",

                    IsSuccess = true
                });

            return RedirectToAction("Index", "Dashboard");
        }


        // =========================================================
        // LOGOUT
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            // Lấy thông tin người dùng trước khi xóa Cookie.
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var userName = User.Identity?.Name;
            var fullName = User.FindFirstValue("FullName");
            var userRole = User.FindFirstValue(ClaimTypes.Role);

            // Ghi nhật ký đăng xuất.
            await _activityLogService.LogAsync(
                new ActivityLogRequest
                {
                    UserId = userId,
                    UserName = userName,
                    FullName = fullName,
                    UserRole = userRole,

                    Action = "Logout",
                    Module = "Authentication",
                    Description = "Cán bộ đăng xuất khỏi hệ thống quản trị.",

                    IsSuccess = true
                });

            // Sau khi ghi nhật ký mới xóa Cookie.
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            await HttpContext.SignOutAsync(MfaPendingCookie);

            TempData["Success"] = "Đã đăng xuất tài khoản.";

            return RedirectToAction(nameof(Login));
        }

        // =========================================================
        // ACCESS DENIED
        // =========================================================

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            return View();
        }
    }
}
