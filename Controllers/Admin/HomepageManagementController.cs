using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [Route("Admin/HomepageManagement")]
    public sealed class HomepageManagementController : StaffBaseController
    {
        private const string ConfigurationKey = "Homepage";

        private const int MaxConfigurationLength = 200_000;

        private const long MaxImageSize = 15 * 1024 * 1024;

        private const long MaxRequestSize = 16 * 1024 * 1024;

        private const string UploadDirectory = "uploads/site";

        private static readonly JsonDocumentOptions JsonOptions = new()
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 32
        };

        private readonly AppDbContext _db;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<HomepageManagementController> _logger;

        public HomepageManagementController(
            AppDbContext db,
            IWebHostEnvironment environment,
            ILogger<HomepageManagementController> logger)
        {
            _db = db;
            _environment = environment;
            _logger = logger;
        }

        // GET: /Admin/HomepageManagement
        [HttpGet("")]
        [Authorize(Policy = "Permission:Homepage.View")]
        [ResponseCache(
            NoStore = true,
            Location = ResponseCacheLocation.None)]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken)
        {
            try
            {
                var configuration = await _db.SiteConfigurations
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.Key == ConfigurationKey,
                        cancellationToken);

                var json = configuration?.ValueJson;

                if (string.IsNullOrWhiteSpace(json))
                {
                    json = "{}";
                }
                else if (!TryValidateJson(json, out json))
                {
                    _logger.LogError(
                        "Cấu hình Homepage trong cơ sở dữ liệu không hợp lệ.");

                    TempData["ErrorMessage"] =
                        "Cấu hình trang chủ không hợp lệ. " +
                        "Vui lòng kiểm tra dữ liệu trước khi chỉnh sửa.";

                    json = "{}";
                }

                ViewBag.ConfigurationJson = json;
                ViewBag.LastUpdatedAt = configuration?.UpdatedAt;
                ViewBag.LastUpdatedBy = configuration?.UpdatedBy;

                return View();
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
                    "Không thể tải cấu hình trang chủ.");

                TempData["ErrorMessage"] =
                    "Không thể tải cấu hình trang chủ. Vui lòng thử lại.";

                ViewBag.ConfigurationJson = "{}";
                ViewBag.LastUpdatedAt = null;
                ViewBag.LastUpdatedBy = null;

                return View();
            }
        }

        // POST: /Admin/HomepageManagement/UploadHeroImage
        // Nhận ảnh riêng để giao diện có thể xem trước trước khi lưu cấu hình.
        [HttpPost("UploadHeroImage")]
        [Authorize(Policy = "Permission:Homepage.Edit")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxRequestSize)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
        [Produces("application/json")]
        public async Task<IActionResult> UploadHeroImage(
            [FromForm(Name = "image")] IFormFile? image,
            CancellationToken cancellationToken)
        {
            if (image == null || image.Length <= 0)
            {
                return BadRequest(new { message = "Vui lòng chọn ảnh cần tải lên." });
            }

            if (image.Length > MaxImageSize)
            {
                return BadRequest(new { message = "Ảnh bìa không được vượt quá 15 MB." });
            }

            string? extension;
            try
            {
                extension = await DetectImageExtensionAsync(image, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể kiểm tra ảnh bìa được tải lên.");
                return BadRequest(new { message = "Không thể đọc tệp ảnh. Vui lòng chọn ảnh khác." });
            }

            var extensionMatches = extension != null &&
                FileExtensionMatches(image.FileName, extension);

            if (!extensionMatches)
            {
                _logger.LogWarning(
                    "Từ chối ảnh bìa. FileName={FileName}, ContentType={ContentType}, " +
                    "Length={Length}, DetectedExtension={DetectedExtension}, ExtensionMatches={ExtensionMatches}",
                    Path.GetFileName(image.FileName), image.ContentType, image.Length,
                    extension ?? "(không nhận diện được)", extensionMatches);

                var message = extension == null
                    ? "Máy chủ không nhận diện được định dạng ảnh. Hỗ trợ JPEG, PNG, WebP, GIF, BMP và TIFF."
                    : "Phần mở rộng tên tệp không khớp với định dạng ảnh thực tế.";

                return BadRequest(new { message });
            }

            string? physicalPath = null;
            try
            {
                var webRoot = _environment.WebRootPath;
                if (string.IsNullOrWhiteSpace(webRoot))
                {
                    _logger.LogError("Không xác định được thư mục wwwroot khi tải ảnh trang chủ.");
                    return StatusCode(StatusCodes.Status500InternalServerError,
                        new { message = "Máy chủ chưa được cấu hình thư mục lưu ảnh." });
                }

                var uploadDirectory = Path.Combine(
                    webRoot,
                    UploadDirectory.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(uploadDirectory);

                var fileName = $"{Guid.NewGuid():N}{extension}";
                physicalPath = Path.Combine(uploadDirectory, fileName);

                await using (var output = new FileStream(
                    physicalPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    FileOptions.Asynchronous))
                {
                    await image.CopyToAsync(output, cancellationToken);
                }

                var imageUrl = $"/{UploadDirectory}/{fileName}";
                _logger.LogInformation("Đã tải ảnh bìa trang chủ lên: {ImageUrl}", imageUrl);
                return Ok(new { imageUrl, url = imageUrl, message = "Tải ảnh lên thành công." });
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                DeleteUploadedFileSafely(physicalPath);
                throw;
            }
            catch (Exception ex)
            {
                DeleteUploadedFileSafely(physicalPath);
                _logger.LogError(ex, "Không thể lưu ảnh bìa trang chủ vào máy chủ.");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "Không thể lưu ảnh lên máy chủ. Vui lòng kiểm tra quyền ghi thư mục lưu ảnh." });
            }
        }

        // POST: /Admin/HomepageManagement/Save
        [HttpPost("Save")]
        [Authorize(Policy = "Permission:Homepage.Edit")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxRequestSize)]
        [RequestFormLimits(
            MultipartBodyLengthLimit = MaxRequestSize,
            ValueLengthLimit = MaxConfigurationLength,
            ValueCountLimit = 20)]
        public async Task<IActionResult> Save(
            [FromForm] string? configurationJson,
            [FromForm] IFormFile? heroImageFile,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(configurationJson))
            {
                TempData["ErrorMessage"] =
                    "Không tìm thấy dữ liệu cấu hình trang chủ.";

                return RedirectToAction(nameof(Index));
            }

            if (configurationJson.Length > MaxConfigurationLength)
            {
                TempData["ErrorMessage"] =
                    "Dữ liệu cấu hình vượt quá giới hạn cho phép.";

                return RedirectToAction(nameof(Index));
            }

            if (!TryValidateJson(configurationJson, out var normalizedJson))
            {
                TempData["ErrorMessage"] =
                    "Dữ liệu cấu hình không hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            JsonObject homepage;

            try
            {
                homepage = JsonNode.Parse(normalizedJson) as JsonObject
                    ?? throw new JsonException(
                        "Cấu hình phải là một JSON object.");
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể đọc cấu hình Homepage.");

                TempData["ErrorMessage"] =
                    "Không thể đọc dữ liệu cấu hình trang chủ.";

                return RedirectToAction(nameof(Index));
            }

            string? detectedExtension = null;

            if (heroImageFile is { Length: > 0 })
            {
                if (heroImageFile.Length > MaxImageSize)
                {
                    TempData["ErrorMessage"] =
                        "Ảnh bìa không được vượt quá 15 MB.";

                    return RedirectToAction(nameof(Index));
                }

                detectedExtension = await DetectImageExtensionAsync(
                    heroImageFile,
                    cancellationToken);

                if (detectedExtension == null)
                {
                    TempData["ErrorMessage"] =
                        "Tệp không phải ảnh JPEG, PNG, WebP, GIF, BMP hoặc TIFF hợp lệ.";

                    return RedirectToAction(nameof(Index));
                }

                if (!FileExtensionMatches(
                    heroImageFile.FileName,
                    detectedExtension))
                {
                    TempData["ErrorMessage"] =
                        "Phần mở rộng của file không khớp với định dạng ảnh.";

                    return RedirectToAction(nameof(Index));
                }
            }

            string? newPhysicalPath = null;

            try
            {
                // Nếu có ảnh mới, lưu ảnh trước khi ghi cấu hình.
                if (heroImageFile is { Length: > 0 } &&
                    detectedExtension != null)
                {
                    var webRoot = _environment.WebRootPath;

                    if (string.IsNullOrWhiteSpace(webRoot))
                    {
                        throw new InvalidOperationException(
                            "Không xác định được thư mục wwwroot.");
                    }

                    var uploadDirectory = Path.Combine(
                        webRoot,
                        UploadDirectory.Replace(
                            '/',
                            Path.DirectorySeparatorChar));

                    Directory.CreateDirectory(uploadDirectory);

                    var fileName =
                        $"{Guid.NewGuid():N}{detectedExtension}";

                    newPhysicalPath = Path.Combine(
                        uploadDirectory,
                        fileName);

                    await using (var output = new FileStream(
                        newPhysicalPath,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None,
                        81920,
                        FileOptions.Asynchronous))
                    {
                        await heroImageFile.CopyToAsync(
                            output,
                            cancellationToken);
                    }

                    // Cập nhật đường dẫn ảnh bìa.
                    // Các thuộc tính cấu hình khác được giữ nguyên.
                    homepage["HeroImageUrl"] =
                        $"/{UploadDirectory}/{fileName}";
                }

                var finalJson = homepage.ToJsonString(
                    new JsonSerializerOptions
                    {
                        WriteIndented = false
                    });

                if (finalJson.Length > MaxConfigurationLength)
                {
                    DeleteUploadedFileSafely(newPhysicalPath);

                    TempData["ErrorMessage"] =
                        "Dữ liệu cấu hình sau khi cập nhật vượt quá giới hạn.";

                    return RedirectToAction(nameof(Index));
                }

                var configuration = await _db.SiteConfigurations
                    .SingleOrDefaultAsync(
                        x => x.Key == ConfigurationKey,
                        cancellationToken);

                var userId =
                    User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub")
                    ?? User.FindFirstValue("userId")
                    ?? User.FindFirstValue("UserId");

                if (configuration == null)
                {
                    configuration = new SiteConfiguration
                    {
                        Key = ConfigurationKey,
                        ValueJson = finalJson,
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = userId
                    };

                    _db.SiteConfigurations.Add(configuration);
                }
                else
                {
                    configuration.ValueJson = finalJson;
                    configuration.UpdatedAt = DateTime.UtcNow;
                    configuration.UpdatedBy = userId;
                }

                await _db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "Quản trị viên {UserId} đã cập nhật cấu hình trang chủ.",
                    userId ?? "Không xác định");

                TempData["SuccessMessage"] =
                    heroImageFile is { Length: > 0 }
                        ? "Đã lưu cấu hình và ảnh bìa trang chủ."
                        : "Đã lưu cấu hình trang chủ.";

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                DeleteUploadedFileSafely(newPhysicalPath);
                throw;
            }
            catch (Exception ex)
            {
                DeleteUploadedFileSafely(newPhysicalPath);

                _logger.LogError(
                    ex,
                    "Không thể lưu cấu hình trang chủ.");

                TempData["ErrorMessage"] =
                    "Không thể lưu cấu hình trang chủ. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }
        }

        private static bool TryValidateJson(
            string json,
            out string normalizedJson)
        {
            normalizedJson = string.Empty;

            try
            {
                using var document = JsonDocument.Parse(
                    json,
                    JsonOptions);

                if (document.RootElement.ValueKind !=
                    JsonValueKind.Object)
                {
                    return false;
                }

                normalizedJson = document.RootElement.GetRawText();

                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static async Task<string?> DetectImageExtensionAsync(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file.Length <= 0 || file.Length > MaxImageSize)
            {
                return null;
            }

            // Đọc tối đa 12 byte đầu để nhận diện chữ ký tệp.
            var header = new byte[12];
            await using var stream = file.OpenReadStream();
            var totalRead = 0;

            while (totalRead < header.Length)
            {
                var read = await stream.ReadAsync(
                    header.AsMemory(totalRead), cancellationToken);
                if (read == 0) break;
                totalRead += read;
            }

            // JPEG / JPG
            if (totalRead >= 3 &&
                header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                return ".jpg";

            // PNG
            if (totalRead >= 8 &&
                header[0] == 0x89 && header[1] == 0x50 &&
                header[2] == 0x4E && header[3] == 0x47 &&
                header[4] == 0x0D && header[5] == 0x0A &&
                header[6] == 0x1A && header[7] == 0x0A)
                return ".png";

            // WebP (RIFF....WEBP)
            if (totalRead >= 12 &&
                header[0] == (byte)'R' && header[1] == (byte)'I' &&
                header[2] == (byte)'F' && header[3] == (byte)'F' &&
                header[8] == (byte)'W' && header[9] == (byte)'E' &&
                header[10] == (byte)'B' && header[11] == (byte)'P')
                return ".webp";

            // GIF87a / GIF89a
            if (totalRead >= 6 && header[0] == (byte)'G' &&
                header[1] == (byte)'I' && header[2] == (byte)'F' &&
                header[3] == (byte)'8' &&
                (header[4] == (byte)'7' || header[4] == (byte)'9') &&
                header[5] == (byte)'a')
                return ".gif";

            // BMP
            if (totalRead >= 2 && header[0] == (byte)'B' && header[1] == (byte)'M')
                return ".bmp";

            // TIFF little-endian (II 42 00) / big-endian (MM 00 42)
            if (totalRead >= 4 &&
                ((header[0] == (byte)'I' && header[1] == (byte)'I' &&
                  header[2] == 0x2A && header[3] == 0x00) ||
                 (header[0] == (byte)'M' && header[1] == (byte)'M' &&
                  header[2] == 0x00 && header[3] == 0x2A)))
                return ".tif";

            return null;
        }

        private static bool FileExtensionMatches(
            string fileName,
            string detectedExtension)
        {
            var suppliedExtension = Path.GetExtension(fileName);

            if (detectedExtension == ".jpg")
            {
                return suppliedExtension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                       suppliedExtension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
            }

            if (detectedExtension == ".tif")
            {
                return suppliedExtension.Equals(".tif", StringComparison.OrdinalIgnoreCase) ||
                       suppliedExtension.Equals(".tiff", StringComparison.OrdinalIgnoreCase);
            }

            return suppliedExtension.Equals(detectedExtension, StringComparison.OrdinalIgnoreCase);
        }

        private void DeleteUploadedFileSafely(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) ||
                string.IsNullOrWhiteSpace(_environment.WebRootPath))
            {
                return;
            }

            try
            {
                var uploadRoot = Path.GetFullPath(
                    Path.Combine(
                        _environment.WebRootPath,
                        "uploads",
                        "site"));

                var fullPath = Path.GetFullPath(path);

                if (!fullPath.StartsWith(
                    uploadRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                {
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
                _logger.LogWarning(
                    ex,
                    "Không thể dọn file ảnh sau lỗi lưu cấu hình.");
            }
        }
    }
}