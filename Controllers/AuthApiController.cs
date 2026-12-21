using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.ApiControllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthApiController : ControllerBase
    {
        private readonly IConfiguration _config;
        private readonly AppDbContext _db;
        private readonly IWebHostEnvironment _env;

        private readonly INotificationService _notificationService;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<AuthApiController> _logger;

        public AuthApiController(
            IConfiguration config,
            AppDbContext db,
            IWebHostEnvironment env,
            INotificationService notificationService,
            IActivityLogService activityLogService,
            ILogger<AuthApiController> logger)
        {
            _config = config;
            _db = db;
            _env = env;
            _notificationService = notificationService;
            _activityLogService = activityLogService;
            _logger = logger;
        }

        // ======================================================
        // REGISTER
        // ======================================================


        [HttpPost("register")]
        public async Task<IActionResult> Register([FromForm] RegisterRequest model)
        {
            const string termsVersion = "1.0";

            // =====================================================
            // 1. KIỂM TRA DỮ LIỆU ĐẦU VÀO
            // =====================================================

            if (model == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu đăng ký không hợp lệ."
                });
            }

            if (string.IsNullOrWhiteSpace(model.FullName) ||
                string.IsNullOrWhiteSpace(model.PhoneNumber) ||
                string.IsNullOrWhiteSpace(model.Password))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng nhập đầy đủ họ tên, số điện thoại và mật khẩu."
                });
            }

            var fullName = model.FullName.Trim();
            var phoneNumber = model.PhoneNumber.Trim();
            var password = model.Password;

            if (password.Length < 6)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mật khẩu phải có ít nhất 6 ký tự."
                });
            }

            // Mã khôi phục là tùy chọn khi đăng ký. Nếu có nhập, kiểm tra
            // giới hạn trước khi băm bằng BCrypt (tối đa 72 byte UTF-8).
            var recoveryCode = string.IsNullOrWhiteSpace(model.RecoveryCode)
                ? null
                : model.RecoveryCode.Trim();

            if (!string.IsNullOrEmpty(recoveryCode))
            {
                var recoveryCodeBytes = Encoding.UTF8.GetByteCount(recoveryCode);

                if (recoveryCode.Length < 10 || recoveryCodeBytes > 72)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Mã khôi phục cần có ít nhất 10 ký tự. Nếu mã quá dài, vui lòng rút ngắn rồi thử lại."
                    });
                }

                if (string.Equals(recoveryCode, password, StringComparison.Ordinal))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Mã khôi phục không được trùng với mật khẩu đăng nhập."
                    });
                }
            }

            // =====================================================
            // 2. BẮT BUỘC ĐỒNG Ý ĐIỀU KHOẢN
            // =====================================================

            if (!model.AgreedToTerms)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng xác nhận đồng ý với Điều khoản sử dụng và Chính sách bảo mật của Thư viện."
                });
            }

            // =====================================================
            // 3. KIỂM TRA SỐ ĐIỆN THOẠI ĐÃ ĐĂNG KÝ
            // =====================================================

            if (await _db.Users.AnyAsync(x => x.PhoneNumber == phoneNumber))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Số điện thoại đã được đăng ký."
                });
            }

            // =====================================================
            // 4. XỬ LÝ ẢNH SELFIE (KHÔNG BẮT BUỘC)
            // =====================================================

            string? selfieImagePath = null;

            if (model.SelfieImage != null && model.SelfieImage.Length > 0)
            {
                // Giới hạn dung lượng ảnh 5MB.
                if (model.SelfieImage.Length > 5 * 1024 * 1024)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Ảnh đại diện không được vượt quá 5MB."
                    });
                }

                var allowedExtensions = new[]
                {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

                var extension = Path.GetExtension(model.SelfieImage.FileName)
                    .ToLowerInvariant();

                if (!allowedExtensions.Contains(extension) ||
                    !model.SelfieImage.ContentType.StartsWith(
                        "image/",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Định dạng ảnh không hợp lệ. Chỉ chấp nhận JPG, PNG hoặc WEBP."
                    });
                }

                if (string.IsNullOrWhiteSpace(_env.WebRootPath))
                {
                    _logger.LogError("WebRootPath chưa được cấu hình.");

                    return StatusCode(500, new
                    {
                        success = false,
                        message = "Không thể xử lý ảnh đăng ký. Vui lòng thử lại sau."
                    });
                }

                var uploadDir = Path.Combine(
                    _env.WebRootPath,
                    "uploads",
                    "citizen"
                );

                Directory.CreateDirectory(uploadDir);

                var fileName = $"{Guid.NewGuid():N}{extension}";
                var filePath = Path.Combine(uploadDir, fileName);

                await using (var stream = new FileStream(
                    filePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    await model.SelfieImage.CopyToAsync(stream);
                }

                selfieImagePath = $"/uploads/citizen/{fileName}";
            }

            // =====================================================
            // 5. TẠO TÀI KHOẢN BẠN ĐỌC
            // =====================================================

            var termsAcceptedAt = DateTime.UtcNow;

            var user = new User
            {
                FullName = fullName,

                // Không thu thập/lưu thông tin CCCD cho tài khoản đăng ký mới.
                CitizenId = null,
                CitizenIdImage = null,

                PhoneNumber = phoneNumber,

                Email = string.IsNullOrWhiteSpace(model.Email)
                    ? null
                    : model.Email.Trim(),

                Organization = string.IsNullOrWhiteSpace(model.Organization)
                    ? null
                    : model.Organization.Trim(),

                ReaderType = string.IsNullOrWhiteSpace(model.ReaderType)
                    ? null
                    : model.ReaderType.Trim(),

                // Ảnh selfie không bắt buộc.
                SelfieImage = selfieImagePath,

                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),

                // Chỉ lưu mã khôi phục đã băm; không lưu mã gốc.
                RecoveryCodeHash = string.IsNullOrEmpty(recoveryCode)
                    ? null
                    : BCrypt.Net.BCrypt.HashPassword(recoveryCode),
                RecoveryCodeUpdatedAt = string.IsNullOrEmpty(recoveryCode)
                    ? null
                    : termsAcceptedAt,

                // Lưu xác nhận điều khoản.
                TermsAccepted = true,
                TermsAcceptedAt = termsAcceptedAt,
                TermsVersion = termsVersion,

                // Tài khoản được kích hoạt ngay sau khi đăng ký hợp lệ.
                Status = "Approved",
                IsActive = true,
                Role = "User",

                CreatedAt = DateTime.UtcNow
            };

            // =====================================================
            // 6. LƯU TÀI KHOẢN
            // =====================================================

            _db.Users.Add(user);

            await _db.SaveChangesAsync();

            // =====================================================
            // 7. GHI NHẬT KÝ HOẠT ĐỘNG
            // =====================================================

            await TryLogActivityAsync(
                action: "Register",
                description: "Người dùng gửi yêu cầu đăng ký tài khoản và xác nhận đồng ý điều khoản sử dụng",
                entityType: "User",
                entityId: user.Id,
                entityName: user.FullName,
                actorUserId: user.Id,
                actorUserName: user.PhoneNumber,
                actorFullName: user.FullName,
                actorRole: user.Role,
                newValues: new
                {
                    user.Id,
                    user.FullName,
                    user.PhoneNumber,
                    user.Role,
                    user.Status,
                    user.CreatedAt,

                    user.TermsAccepted,
                    user.TermsAcceptedAt,
                    user.TermsVersion,
                    HasRecoveryCode = !string.IsNullOrEmpty(user.RecoveryCodeHash)
                }
            );

            // =====================================================
            // 8. TRẢ KẾT QUẢ
            // =====================================================

            return Ok(new
            {
                success = true,
                message = "Đăng ký tài khoản thành công. Bạn có thể đăng nhập và sử dụng các dịch vụ của Thư viện."
            });
        }



        // ======================================================
        // LOGIN
        // ======================================================
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest model)
        {
            if (model == null ||
                string.IsNullOrWhiteSpace(model.PhoneNumber) ||
                string.IsNullOrWhiteSpace(model.Password))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng nhập số điện thoại và mật khẩu."
                });
            }

            var phoneNumber = model.PhoneNumber.Trim();

            var user = await _db.Users
                .Include(u => u.Wallet)
                .FirstOrDefaultAsync(x => x.PhoneNumber == phoneNumber);

            if (user == null ||
                string.IsNullOrWhiteSpace(user.PasswordHash) ||
                !BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Sai thông tin đăng nhập."
                });
            }

            // Từ chối tài khoản đã bị khóa hoặc xóa.
            if (user.Status == "Locked" || user.Status == "Deleted")
            {
                return Unauthorized(new
                {
                    success = false,
                    message = user.Status == "Locked"
                        ? "Tài khoản của bạn hiện đang bị khóa."
                        : "Tài khoản của bạn đã bị vô hiệu hóa."
                });
            }

            // Tương thích với tài khoản cũ đang Pending:
            // hệ thống không còn cơ chế duyệt nên kích hoạt khi đăng nhập hợp lệ.
            if (user.Status == "Pending")
            {
                user.Status = "Approved";
                user.IsActive = true;
            }

            // Không cho phép đăng nhập nếu tài khoản không ở trạng thái hợp lệ
            // hoặc đã bị vô hiệu hóa từ trang quản trị.
            if (user.Status != "Approved" || !user.IsActive)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Tài khoản hiện không hoạt động. Vui lòng liên hệ Thư viện."
                });
            }

            var accessToken = GenerateJwtToken(user);
            var rawRefreshToken = GenerateRawRefreshToken();

            var refreshToken = new RefreshToken
            {
                UserId = user.Id,
                TokenHash = BCrypt.Net.BCrypt.HashPassword(rawRefreshToken),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IsRevoked = false
            };

            _db.RefreshTokens.Add(refreshToken);
            await _db.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "Login",
                description: "Người dùng đăng nhập thành công",
                entityType: "User",
                entityId: user.Id,
                entityName: user.FullName,
                actorUserId: user.Id,
                actorUserName: user.PhoneNumber,
                actorFullName: user.FullName,
                actorRole: user.Role,
                newValues: new
                {
                    LoginAt = DateTime.UtcNow,
                    RefreshTokenExpiresAt = refreshToken.ExpiresAt
                });

            return Ok(new
            {
                success = true,
                accessToken,
                refreshToken = rawRefreshToken,
                user = new
                {
                    user.Id,
                    user.FullName,
                    user.PhoneNumber,
                    user.Role,
                    Coins = user.Wallet?.Balance ?? 0
                }
            });
        }


        // ======================================================
        // REFRESH TOKEN
        // ======================================================
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.RefreshToken))
                return Unauthorized(new { message = "Refresh token is required" });

            var validTokens = await _db.RefreshTokens
                .Where(x => !x.IsRevoked && x.ExpiresAt > DateTime.UtcNow)
                .ToListAsync();

            RefreshToken? stored = null;

            foreach (var token in validTokens)
            {
                if (BCrypt.Net.BCrypt.Verify(request.RefreshToken, token.TokenHash))
                {
                    stored = token;
                    break;
                }
            }

            if (stored == null)
                return Unauthorized(new { message = "Invalid refresh token" });

            var user = await _db.Users.FindAsync(stored.UserId);
            if (user == null)
                return Unauthorized(new { message = "User not found" });

            // Tương thích với tài khoản cũ đang Pending.
            // Kích hoạt tài khoản khi người dùng chứng minh đang sở hữu refresh token hợp lệ.
            if (user.Status == "Pending")
            {
                user.Status = "Approved";
                user.IsActive = true;
            }

            // Không cấp token mới cho tài khoản bị khóa, đã xóa
            // hoặc đang bị vô hiệu hóa.
            if (user.Status != "Approved" || !user.IsActive)
            {
                stored.IsRevoked = true;
                await _db.SaveChangesAsync();

                return Unauthorized(new
                {
                    message = "Tài khoản không hoạt động hoặc đã bị khóa."
                });
            }

            // revoke old token
            stored.IsRevoked = true;

            // create new refresh token
            var newRawToken = GenerateRawRefreshToken();

            _db.RefreshTokens.Add(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = BCrypt.Net.BCrypt.HashPassword(newRawToken),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IsRevoked = false
            });

            await _db.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "RefreshToken",
                description: "Người dùng làm mới access token và refresh token",
                entityType: "User",
                entityId: user.Id,
                entityName: user.FullName,
                actorUserId: user.Id,
                actorUserName: user.PhoneNumber,
                actorFullName: user.FullName,
                actorRole: user.Role,
                newValues: new
                {
                    RefreshedAt = DateTime.UtcNow,
                    NewRefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7)
                });

            return Ok(new
            {
                accessToken = GenerateJwtToken(user),
                refreshToken = newRawToken
            });
        }

        // ======================================================
        // SETUP / CHANGE RECOVERY CODE
        // ======================================================
        [Authorize(Roles = "User")]
        [HttpPost("recovery-code/setup")]
        public async Task<IActionResult> SetupRecoveryCode(
            [FromBody] SetRecoveryCodeRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.RecoveryCode))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng nhập mã khôi phục."
                });
            }

            var recoveryCode = request.RecoveryCode.Trim();

            // BCrypt chỉ xử lý tối đa 72 byte đầu vào.
            var recoveryCodeBytes = Encoding.UTF8.GetByteCount(recoveryCode);

            if (recoveryCodeBytes < 10 || recoveryCodeBytes > 72)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã khôi phục phải có ít nhất 10 byte và không vượt quá 72 byte UTF-8."
                });
            }

            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Không xác định được tài khoản."
                });
            }

            var user = await _db.Users.FirstOrDefaultAsync(x =>
                x.Id == userId &&
                x.Role == "User");

            if (user == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài khoản bạn đọc."
                });
            }

            if (user.Status != "Approved" || !user.IsActive)
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Tài khoản không hoạt động."
                });
            }

            var isFirstSetup =
                string.IsNullOrWhiteSpace(user.RecoveryCodeHash);

            // Nếu đã thiết lập mã khôi phục trước đó,
            // bắt buộc xác nhận bằng mật khẩu hiện tại.
            if (!isFirstSetup)
            {
                if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                    string.IsNullOrWhiteSpace(user.PasswordHash) ||
                    !BCrypt.Net.BCrypt.Verify(
                        request.CurrentPassword,
                        user.PasswordHash))
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "Mật khẩu hiện tại không chính xác."
                    });
                }
            }

            // Không cho phép dùng lại chính mật khẩu đăng nhập
            // làm mã khôi phục.
            if (!string.IsNullOrWhiteSpace(user.PasswordHash) &&
                BCrypt.Net.BCrypt.Verify(
                    recoveryCode,
                    user.PasswordHash))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã khôi phục không được trùng với mật khẩu đăng nhập."
                });
            }

            user.RecoveryCodeHash =
                BCrypt.Net.BCrypt.HashPassword(recoveryCode);

            user.RecoveryCodeUpdatedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            await TryLogActivityAsync(
                action: isFirstSetup
                    ? "SetupRecoveryCode"
                    : "ChangeRecoveryCode",
                description: isFirstSetup
                    ? "Bạn đọc thiết lập mã khôi phục mật khẩu."
                    : "Bạn đọc thay đổi mã khôi phục mật khẩu.",
                entityType: "User",
                entityId: user.Id,
                entityName: user.FullName,
                actorUserId: user.Id,
                actorUserName: user.PhoneNumber,
                actorFullName: user.FullName,
                actorRole: user.Role
            );

            return Ok(new
            {
                success = true,
                message = isFirstSetup
                    ? "Thiết lập mã khôi phục thành công."
                    : "Thay đổi mã khôi phục thành công.",
                recoveryCodeUpdatedAt = user.RecoveryCodeUpdatedAt
            });
        }




        // ======================================================
        // RESET PASSWORD USING RECOVERY CODE
        // POST: /api/auth/recovery/reset
        // ======================================================
        [AllowAnonymous]
        [HttpPost("recovery/reset")]
        public async Task<IActionResult> ResetPassword(
            [FromBody] ResetPasswordRequest request)
        {
            const string genericMessage =
                "Không thể khôi phục mật khẩu. Vui lòng kiểm tra lại thông tin.";

            if (request == null ||
                string.IsNullOrWhiteSpace(request.PhoneNumber) ||
                string.IsNullOrWhiteSpace(request.RecoveryCode) ||
                string.IsNullOrWhiteSpace(request.NewPassword) ||
                string.IsNullOrWhiteSpace(request.ConfirmPassword))
            {
                return BadRequest(new
                {
                    success = false,
                    message = genericMessage
                });
            }

            var phoneNumber = request.PhoneNumber.Trim();
            var recoveryCode = request.RecoveryCode.Trim();
            var newPassword = request.NewPassword;

            // Giữ thống nhất chính sách mật khẩu tối thiểu 6 ký tự.
            // Giới hạn 72 byte để phù hợp giới hạn đầu vào của BCrypt.
            if (newPassword.Length < 6 ||
                Encoding.UTF8.GetByteCount(newPassword) > 72 ||
                !string.Equals(
                    newPassword,
                    request.ConfirmPassword,
                    StringComparison.Ordinal) ||
                recoveryCode.Length < 10 ||
                Encoding.UTF8.GetByteCount(recoveryCode) > 72)
            {
                return BadRequest(new
                {
                    success = false,
                    message = genericMessage
                });
            }

            // Chỉ tài khoản bạn đọc mới được tự khôi phục.
            // Dùng thông báo chung để tránh tiết lộ số điện thoại có tài khoản hay không.
            var user = await _db.Users.FirstOrDefaultAsync(x =>
                x.PhoneNumber == phoneNumber &&
                x.Role == "User");

            if (user == null ||
                user.Status != "Approved" ||
                !user.IsActive ||
                string.IsNullOrWhiteSpace(user.RecoveryCodeHash))
            {
                return BadRequest(new
                {
                    success = false,
                    message = genericMessage
                });
            }

            bool recoveryCodeValid;

            try
            {
                recoveryCodeValid = BCrypt.Net.BCrypt.Verify(
                    recoveryCode,
                    user.RecoveryCodeHash);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể xác minh mã khôi phục cho UserId {UserId}.",
                    user.Id);

                recoveryCodeValid = false;
            }

            if (!recoveryCodeValid)
            {
                return BadRequest(new
                {
                    success = false,
                    message = genericMessage
                });
            }

            // Không cho phép sử dụng chính mã khôi phục làm mật khẩu mới.
            if (BCrypt.Net.BCrypt.Verify(
                newPassword,
                user.RecoveryCodeHash))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mật khẩu mới không được trùng với mã khôi phục."
                });
            }

            var now = DateTime.UtcNow;

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            user.PasswordChangedAt = now;
            user.UpdatedAt = now;

            // Thu hồi mọi refresh token còn hiệu lực để buộc các thiết bị
            // đăng nhập lại bằng mật khẩu mới.
            var activeTokens = await _db.RefreshTokens
                .Where(x => x.UserId == user.Id && !x.IsRevoked)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.IsRevoked = true;
            }

            await _db.SaveChangesAsync();

            await TryLogActivityAsync(
                action: "ResetPassword",
                description: "Bạn đọc đặt lại mật khẩu bằng mã khôi phục.",
                entityType: "User",
                entityId: user.Id,
                entityName: user.FullName,
                actorUserId: user.Id,
                actorUserName: user.PhoneNumber,
                actorFullName: user.FullName,
                actorRole: user.Role,
                newValues: new
                {
                    PasswordChangedAt = now,
                    RevokedRefreshTokenCount = activeTokens.Count
                });

            return Ok(new
            {
                success = true,
                message = "Đặt lại mật khẩu thành công. Bạn có thể đăng nhập bằng mật khẩu mới."
            });
        }

        // ======================================================
        // PROFILE
        // ======================================================
        [Authorize]
        [HttpGet("profile")]
        public async Task<IActionResult> Profile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var user = await _db.Users
                .Include(u => u.Wallet)
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user == null) return NotFound();

            return Ok(new
            {
                user.Id,
                user.FullName,
                user.PhoneNumber,
                user.Email,
                user.Role,
                user.Gender,
                user.Organization,
                user.ReaderType,
                user.DateOfBirth,
                user.Status,
                avatar = user.Avatar,
                Coins = user.Wallet?.Balance ?? 0
            });
        }

        // ======================================================
        // LOGOUT
        // ======================================================
        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Không xác định được tài khoản đăng xuất."
                });
            }

            // Lấy các Refresh Token còn hiệu lực của người dùng.
            var tokens = _db.RefreshTokens
                .Where(x => x.UserId == userId && !x.IsRevoked);

            // Đếm số token trước khi thu hồi.
            var revokedCount = await tokens.CountAsync();

            // Lấy danh sách token cần thu hồi.
            var tokenList = await tokens.ToListAsync();

            // Thu hồi toàn bộ Refresh Token còn hiệu lực.
            foreach (var token in tokenList)
            {
                token.IsRevoked = true;
            }

            // Lưu thay đổi.
            await _db.SaveChangesAsync();

            // Ghi nhật ký hoạt động.
            await TryLogActivityAsync(
                action: "Logout",
                description: "Người dùng đăng xuất và thu hồi refresh token",
                entityType: "User",
                entityId: userId,
                actorUserId: userId,
                actorUserName: User.Identity?.Name,
                actorFullName: User.FindFirstValue("FullName"),
                actorRole: User.FindFirstValue(ClaimTypes.Role),
                newValues: new
                {
                    LogoutAt = DateTime.UtcNow,
                    RevokedRefreshTokenCount = revokedCount
                });

            return Ok(new
            {
                success = true,
                message = "Đăng xuất thành công.",
                revokedTokenCount = revokedCount
            });
        }

        private async Task TryLogActivityAsync(
            string action,
            string description,
            string? entityType = null,
            string? entityId = null,
            string? entityName = null,
            string? actorUserId = null,
            string? actorUserName = null,
            string? actorFullName = null,
            string? actorRole = null,
            object? oldValues = null,
            object? newValues = null)
        {
            try
            {
                await _activityLogService.LogAsync(new ActivityLogRequest
                {
                    UserId = actorUserId ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
                    UserName = actorUserName ?? User.Identity?.Name,
                    FullName = actorFullName ?? User.FindFirstValue("FullName"),
                    UserRole = actorRole ?? User.FindFirstValue(ClaimTypes.Role),
                    Action = action,
                    Module = "Authentication",
                    Description = description,
                    EntityType = entityType,
                    EntityId = entityId,
                    EntityName = entityName,
                    OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                    IsSuccess = true
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Không thể ghi ActivityLog cho AuthApiController. Action: {Action}, EntityId: {EntityId}",
                    action, entityId);
            }
        }

        // ======================================================
        // JWT
        // ======================================================
        private string GenerateJwtToken(User user)
        {
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.FullName ?? ""),
                new Claim(ClaimTypes.Role, user.Role ?? "User")
            };

            var token = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(
                    int.Parse(_config["Jwt:ExpireMinutes"] ?? "120")),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private string GenerateRawRefreshToken()
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        }
    }

    // ======================================================
    // DTO
    // ======================================================

    public class RegisterRequest
    {
        public string? FullName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Password { get; set; }

        // Không bắt buộc. Nếu có, backend sẽ băm trước khi lưu.
        public string? RecoveryCode { get; set; }

        public bool AgreedToTerms { get; set; }

        public string? Email { get; set; }
        public string? Organization { get; set; }
        public string? ReaderType { get; set; }

        public IFormFile? SelfieImage { get; set; }
    }

    public class LoginRequest
    {
        public string PhoneNumber { get; set; }
        public string Password { get; set; }
    }

    public class RefreshRequest
    {
        public string RefreshToken { get; set; }
    }


    public class ResetPasswordRequest
    {
        public string PhoneNumber { get; set; } = string.Empty;

        public string RecoveryCode { get; set; } = string.Empty;

        public string NewPassword { get; set; } = string.Empty;

        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class SetRecoveryCodeRequest
    {
        public string RecoveryCode { get; set; } = string.Empty;

        public string? CurrentPassword { get; set; }
    }

}