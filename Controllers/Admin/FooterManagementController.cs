
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public sealed class FooterManagementController : StaffBaseController
    {
        private const string ConfigurationKey = "Footer";
        private const long MaxLogoSize = 2 * 1024 * 1024;
        private const long MaxRequestSize = 3 * 1024 * 1024;
        private const int MaxConfigurationLength = 200_000;
        private const int MaxLinksPerGroup = 30;

        private const string LogoDirectory = "uploads/site";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly AppDbContext _db;
        private readonly ILogger<FooterManagementController> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly IActivityLogService _activityLogService;

        public FooterManagementController(
            AppDbContext db,
            ILogger<FooterManagementController> logger,
            IWebHostEnvironment environment,
            IActivityLogService activityLogService)
        {
            _db = db;
            _logger = logger;
            _environment = environment;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogFooterActivityAsync(
            FooterSettingsViewModel? oldSettings,
            FooterSettingsViewModel newSettings)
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

                        Action = "Update",
                        Module = "Footer",
                        Description = "Cập nhật cấu hình chân trang website.",

                        EntityType = "SiteConfiguration",
                        EntityId = ConfigurationKey,
                        EntityName = "Cấu hình Footer",

                        OldValues = oldSettings == null
                            ? null
                            : JsonSerializer.Serialize(oldSettings, JsonOptions),

                        NewValues = JsonSerializer.Serialize(newSettings, JsonOptions),

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Không để lỗi ghi nhật ký ảnh hưởng đến việc lưu cấu hình Footer.
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký cập nhật cấu hình Footer.");
            }
        }

        [HttpGet]
        [Authorize(Policy = "Permission:Footer.View")]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken)
        {
            var configuration = await _db.SiteConfigurations
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Key == ConfigurationKey,
                    cancellationToken);

            var model = CreateDefaultSettings();

            if (configuration != null)
            {
                try
                {
                    var saved =
                        JsonSerializer.Deserialize<FooterSettingsViewModel>(
                            configuration.ValueJson,
                            JsonOptions);

                    if (saved == null)
                    {
                        SetConfigurationLoadError();
                    }
                    else
                    {
                        model = saved;
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError(
                        ex,
                        "JSON cấu hình Footer không hợp lệ.");

                    SetConfigurationLoadError();
                }
            }

            ViewData["UpdatedAt"] = configuration?.UpdatedAt;

            return View(model);
        }

        [HttpPost]
        [Authorize(Policy = "Permission:Footer.Edit")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxRequestSize)]
        public async Task<IActionResult> Index(
            FooterSettingsViewModel model,
            IFormFile? logoFile,
            CancellationToken cancellationToken)
        {
            if (model == null)
            {
                return BadRequest();
            }

            ValidateLinks(model.AboutLinks, nameof(model.AboutLinks));
            ValidateLinks(model.ResourceLinks, nameof(model.ResourceLinks));

            if (!IsSafeLocalAssetPath(model.LogoUrl))
            {
                ModelState.AddModelError(
                    nameof(model.LogoUrl),
                    "Logo phải là đường dẫn tài nguyên nội bộ hợp lệ.");
            }

            string? detectedExtension = null;

            if (logoFile is { Length: > 0 })
            {
                if (logoFile.Length > MaxLogoSize)
                {
                    ModelState.AddModelError(
                        nameof(logoFile),
                        "Ảnh logo không được vượt quá 2 MB.");
                }
                else
                {
                    detectedExtension =
                        await DetectImageExtensionAsync(
                            logoFile,
                            cancellationToken);

                    if (detectedExtension == null)
                    {
                        ModelState.AddModelError(
                            nameof(logoFile),
                            "File không phải ảnh JPG, PNG hoặc WebP hợp lệ.");
                    }
                    else if (!FileExtensionMatches(
                        logoFile.FileName,
                        detectedExtension))
                    {
                        ModelState.AddModelError(
                            nameof(logoFile),
                            "Phần mở rộng file không khớp với định dạng ảnh.");
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            string json;

            // Nếu có upload, đường dẫn logo sẽ được cập nhật trước khi serialize.
            string? newPhysicalPath = null;

            try
            {
                if (logoFile is { Length: > 0 } &&
                    detectedExtension != null)
                {
                    var webRoot = _environment.WebRootPath;

                    if (string.IsNullOrWhiteSpace(webRoot))
                    {
                        ModelState.AddModelError(
                            string.Empty,
                            "Không xác định được thư mục wwwroot của ứng dụng.");

                        return View(model);
                    }

                    var uploadDirectory = Path.Combine(
                        webRoot,
                        "uploads",
                        "site");

                    Directory.CreateDirectory(uploadDirectory);

                    var fileName = $"{Guid.NewGuid():N}{detectedExtension}";

                    newPhysicalPath = Path.Combine(
                        uploadDirectory,
                        fileName);

                    await using (var output = new FileStream(
                        newPhysicalPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        bufferSize: 81920,
                        options: FileOptions.Asynchronous))
                    {
                        await logoFile.CopyToAsync(
                            output,
                            cancellationToken);
                    }

                    model.LogoUrl = $"/{LogoDirectory}/{fileName}";
                }

                json = JsonSerializer.Serialize(model, JsonOptions);

                if (json.Length > MaxConfigurationLength)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Tổng dữ liệu cấu hình vượt quá giới hạn cho phép.");

                    DeleteUploadedFileSafely(newPhysicalPath);

                    return View(model);
                }

                var configuration = await _db.SiteConfigurations
                    .SingleOrDefaultAsync(
                        x => x.Key == ConfigurationKey,
                        cancellationToken);

                FooterSettingsViewModel? oldSettings = null;

                if (configuration != null)
                {
                    try
                    {
                        oldSettings =
                            JsonSerializer.Deserialize<FooterSettingsViewModel>(
                                configuration.ValueJson,
                                JsonOptions);
                    }
                    catch (JsonException ex)
                    {
                        // Cấu hình cũ không đọc được: vẫn cho phép lưu cấu hình mới,
                        // đồng thời ghi nhận cảnh báo để quản trị viên kiểm tra.
                        _logger.LogWarning(
                            ex,
                            "Không thể đọc cấu hình Footer cũ để ghi nhật ký thay đổi.");
                    }
                }

                var userId = User.FindFirstValue(
                    ClaimTypes.NameIdentifier);

                if (configuration == null)
                {
                    configuration = new SiteConfiguration
                    {
                        Key = ConfigurationKey,
                        ValueJson = json,
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = userId
                    };

                    _db.SiteConfigurations.Add(configuration);
                }
                else
                {
                    configuration.ValueJson = json;
                    configuration.UpdatedAt = DateTime.UtcNow;
                    configuration.UpdatedBy = userId;
                }

                await _db.SaveChangesAsync(cancellationToken);

                // Chỉ ghi ActivityLogs sau khi cấu hình đã được lưu thành công.
                await LogFooterActivityAsync(oldSettings, model);

                _logger.LogInformation(
                    "Admin {UserId} đã cập nhật cấu hình Footer.",
                    userId ?? "Unknown");

                TempData["SuccessMessage"] =
                    "Đã lưu cấu hình chân trang thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                DeleteUploadedFileSafely(newPhysicalPath);
                throw;
            }
            catch (Exception ex) when (
                ex is DbUpdateException ||
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is JsonException)
            {
                DeleteUploadedFileSafely(newPhysicalPath);

                _logger.LogError(
                    ex,
                    "Không thể lưu cấu hình Footer hoặc file logo.");

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu cấu hình. Vui lòng kiểm tra nhật ký máy chủ và thử lại.");

                return View(model);
            }
        }

        private static async Task<string?> DetectImageExtensionAsync(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file.Length <= 0 || file.Length > MaxLogoSize)
            {
                return null;
            }

            var header = new byte[12];

            await using var stream = file.OpenReadStream();

            var totalRead = 0;

            while (totalRead < header.Length)
            {
                var read = await stream.ReadAsync(
                    header.AsMemory(totalRead),
                    cancellationToken);

                if (read == 0)
                {
                    break;
                }

                totalRead += read;
            }

            // JPEG
            if (totalRead >= 3 &&
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF)
            {
                return ".jpg";
            }

            // PNG
            if (totalRead >= 8 &&
                header[0] == 0x89 &&
                header[1] == 0x50 &&
                header[2] == 0x4E &&
                header[3] == 0x47 &&
                header[4] == 0x0D &&
                header[5] == 0x0A &&
                header[6] == 0x1A &&
                header[7] == 0x0A)
            {
                return ".png";
            }

            // WebP: RIFF....WEBP
            if (totalRead >= 12 &&
                header[0] == (byte)'R' &&
                header[1] == (byte)'I' &&
                header[2] == (byte)'F' &&
                header[3] == (byte)'F' &&
                header[8] == (byte)'W' &&
                header[9] == (byte)'E' &&
                header[10] == (byte)'B' &&
                header[11] == (byte)'P')
            {
                return ".webp";
            }

            return null;
        }

        private static bool FileExtensionMatches(
            string fileName,
            string detectedExtension)
        {
            var suppliedExtension = Path.GetExtension(fileName);

            if (string.Equals(
                detectedExtension,
                ".jpg",
                StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(
                           suppliedExtension,
                           ".jpg",
                           StringComparison.OrdinalIgnoreCase)
                    || string.Equals(
                           suppliedExtension,
                           ".jpeg",
                           StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(
                suppliedExtension,
                detectedExtension,
                StringComparison.OrdinalIgnoreCase);
        }

        private void ValidateLinks(
            string? value,
            string propertyName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            var lines = value.Split(
                new[] { "\r\n", "\n" },
                StringSplitOptions.RemoveEmptyEntries);

            if (lines.Length > MaxLinksPerGroup)
            {
                ModelState.AddModelError(
                    propertyName,
                    $"Mỗi nhóm chỉ được có tối đa {MaxLinksPerGroup} liên kết.");

                return;
            }

            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                var separator = line.IndexOf('|');

                if (separator <= 0 ||
                    separator != line.LastIndexOf('|'))
                {
                    AddInvalidLinkError(propertyName);
                    return;
                }

                var label = line[..separator].Trim();
                var route = line[(separator + 1)..].Trim();

                if (label.Length == 0 ||
                    label.Length > 150 ||
                    !IsSafeLocalRoute(route))
                {
                    AddInvalidLinkError(propertyName);
                    return;
                }
            }
        }

        private void AddInvalidLinkError(string propertyName)
        {
            ModelState.AddModelError(
                propertyName,
                "Một liên kết không hợp lệ. Mỗi dòng cần theo dạng Tên liên kết|/duong-dan.");
        }

        private static bool IsSafeLocalRoute(string route)
        {
            if (string.IsNullOrWhiteSpace(route) ||
                !route.StartsWith("/", StringComparison.Ordinal) ||
                route.StartsWith("//", StringComparison.Ordinal) ||
                route.Contains('\\') ||
                route.Any(char.IsControl))
            {
                return false;
            }

            if (route.Any(char.IsWhiteSpace) ||
                route.Contains('?') ||
                route.Contains('#'))
            {
                return false;
            }

            if (route.Split('/').Any(segment => segment is "." or ".."))
            {
                return false;
            }

            return !Uri.TryCreate(route, UriKind.Absolute, out _);
        }

        private static bool IsSafeLocalAssetPath(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return true;
            }

            var path = value.Trim();

            if (!path.StartsWith("/", StringComparison.Ordinal) ||
                path.StartsWith("//", StringComparison.Ordinal) ||
                path.Contains('\\') ||
                path.Any(char.IsControl) ||
                path.Contains('?') ||
                path.Contains('#'))
            {
                return false;
            }

            if (Uri.TryCreate(path, UriKind.Absolute, out _))
            {
                return false;
            }

            var segments = path.Split('/');

            return !segments.Any(
                segment => segment is "." or "..");
        }

        private void DeleteUploadedFileSafely(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                var webRoot = _environment.WebRootPath;

                if (string.IsNullOrWhiteSpace(webRoot))
                {
                    return;
                }

                var uploadRoot = Path.GetFullPath(
                    Path.Combine(webRoot, "uploads", "site"));

                var fullPath = Path.GetFullPath(path);

                if (!fullPath.StartsWith(
                    uploadRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning(
                        "Bỏ qua thao tác dọn file nằm ngoài thư mục upload.");

                    return;
                }

                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException)
            {
                _logger.LogError(
                    ex,
                    "Không thể dọn file logo tạm sau lỗi lưu cấu hình.");
            }
        }

        private void SetConfigurationLoadError()
        {
            ViewData["LoadError"] =
                "Cấu hình Footer trong database không hợp lệ. Hãy kiểm tra nhật ký trước khi lưu thay đổi.";
        }

        private static FooterSettingsViewModel CreateDefaultSettings()
        {
            return new FooterSettingsViewModel
            {
                LogoUrl = "/logo-pt.jpg",
                LibraryName = "THƯ VIỆN TỈNH PHÚ THỌ",
                Description = "Kho tri thức số phục vụ học tập, nghiên cứu và phát triển cộng đồng. Cung cấp tài liệu điện tử, sách nói, địa chí và nguồn học liệu mở cho người dân tỉnh Phú Thọ.",
                AboutLinksTitle = "Về thư viện",
                AboutLinks = "Giới thiệu|/gioi-thieu\nCơ cấu tổ chức|/co-cau-to-chuc\nHướng dẫn sử dụng|/huong-dan\nLiên hệ|/lien-he",
                ResourceLinksTitle = "Hỗ trợ bạn đọc",
                ResourceLinks = "Hướng dẫn tra cứu|/huong-dan\nHướng dẫn sử dụng|/huong-dan\nLiên hệ thư viện|/lien-he",
                Address = "Đường Trần Phú, Phường Việt Trì, tỉnh Phú Thọ",
                Phone = "0210 3846 055",
                Email = "thuvien@phutho.gov.vn",
                Website = "thuvien.phutho.gov.vn",
                CopyrightText = "© BẢN QUYỀN THUỘC VỀ SỞ VĂN HÓA THỂ THAO VÀ DU LỊCH TỈNH PHÚ THỌ",
                DeveloperText = "DO CÔNG TY TNHH TƯ VẤN ĐẦU TƯ VÀ PHÁT TRIỂN TÂM VIỆT PHÁT TRIỂN",
                ShowBookCount = true,
                ShowOnlineBadge = false,
                ShowContact = true
            };
        }



    }

    public sealed class FooterSettingsViewModel
    {
        [StringLength(1000)]
        public string LogoUrl { get; set; } = "/logo-pt.jpg";

        [Required(ErrorMessage = "Vui lòng nhập tên thư viện.")]
        [StringLength(200)]
        public string LibraryName { get; set; } = string.Empty;

        [StringLength(2000)]
        public string Description { get; set; } = string.Empty;

        [StringLength(100)]
        public string AboutLinksTitle { get; set; } = string.Empty;

        [StringLength(5000)]
        public string AboutLinks { get; set; } = string.Empty;

        [StringLength(100)]
        public string ResourceLinksTitle { get; set; } = string.Empty;

        [StringLength(5000)]
        public string ResourceLinks { get; set; } = string.Empty;

        [StringLength(500)]
        public string Address { get; set; } = string.Empty;

        [StringLength(50)]
        public string Phone { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "Địa chỉ email không hợp lệ.")]
        [StringLength(254)]
        public string Email { get; set; } = string.Empty;

        [StringLength(255)]
        public string Website { get; set; } = string.Empty;

        [StringLength(1000)]
        public string CopyrightText { get; set; } = string.Empty;

        [StringLength(1000)]
        public string DeveloperText { get; set; } = string.Empty;

        public bool ShowBookCount { get; set; } = true;

        public bool ShowOnlineBadge { get; set; } = false;

        public bool ShowContact { get; set; } = true;
    }
}
