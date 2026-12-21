
using Ganss.Xss;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public sealed class SitePagesManagementController : StaffBaseController
    {
        private readonly AppDbContext _db;
        private readonly ILogger<SitePagesManagementController> _logger;
        private readonly HtmlSanitizer _htmlSanitizer;
        private readonly IWebHostEnvironment _environment;
        private readonly IActivityLogService _activityLogService;

        private const long MaxContentImageBytes = 5 * 1024 * 1024;

        public SitePagesManagementController(
            AppDbContext db,
            ILogger<SitePagesManagementController> logger,
            IWebHostEnvironment environment,
            IActivityLogService activityLogService)
        {
            _db = db;
            _logger = logger;
            _environment = environment;
            _activityLogService = activityLogService;

            _htmlSanitizer = new HtmlSanitizer();

            // Bảo vệ nội dung HTML do Quill tạo ra, đồng thời giữ các định dạng
            // cần thiết khi lưu và hiển thị trang (căn lề, thụt đầu dòng, màu sắc...).
            // Không mở rộng whitelist sang script, iframe, form hoặc nội dung nhúng tùy ý.
            _htmlSanitizer.AllowedTags.Remove("iframe");
            _htmlSanitizer.AllowedTags.Remove("form");
            _htmlSanitizer.AllowedTags.Remove("input");
            _htmlSanitizer.AllowedTags.Remove("button");

            // Quill sử dụng class ql-align-* và ql-indent-* để biểu diễn căn lề/thụt dòng.
            _htmlSanitizer.AllowedAttributes.Add("class");

            foreach (var cssClass in new[]
            {
                "ql-align-left",
                "ql-align-center",
                "ql-align-right",
                "ql-align-justify",
                "ql-indent-1",
                "ql-indent-2",
                "ql-indent-3",
                "ql-indent-4",
                "ql-indent-5",
                "ql-indent-6",
                "ql-indent-7",
                "ql-indent-8"
            })
            {
                _htmlSanitizer.AllowedClasses.Add(cssClass);
            }

            // Một số định dạng Quill được lưu bằng inline style.
            // Chỉ cho phép các thuộc tính trình bày thông dụng, không cho phép CSS nguy hiểm.
            foreach (var cssProperty in new[]
            {
                "text-align",
                "direction",
                "color",
                "background-color",
                "font-family",
                "font-size",
                "text-decoration",
                "vertical-align",
                "white-space",
                "margin-left"
            })
            {
                _htmlSanitizer.AllowedCssProperties.Add(cssProperty);
            }
        }

        [HttpGet]
        [Authorize(Policy = "Permission:SitePages.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            CancellationToken cancellationToken)
        {
            var query = _db.SitePages.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var search = keyword.Trim();

                query = query.Where(p =>
                    p.Title.Contains(search) ||
                    p.Slug.Contains(search));
            }

            if (status == "published")
            {
                query = query.Where(p => p.IsPublished);
            }
            else if (status == "draft")
            {
                query = query.Where(p => !p.IsPublished);
            }

            var pages = await query
                .OrderByDescending(p => p.UpdatedAt)
                .ToListAsync(cancellationToken);

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;

            return View(pages);
        }

        [HttpGet]
        [Authorize(Policy = "Permission:SitePages.Create")]
        public IActionResult Create(
     string? slug,
     string? returnUrl)
        {
            var normalizedSlug = NormalizeSlug(slug);

            if (!string.IsNullOrWhiteSpace(normalizedSlug) &&
                !Regex.IsMatch(
                    normalizedSlug,
                    @"^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            {
                normalizedSlug = string.Empty;
            }

            var model = new SitePage
            {
                Slug = normalizedSlug,
                Title = GetDefaultPageTitle(normalizedSlug)
            };

            ViewBag.ReturnUrl = Url.IsLocalUrl(returnUrl)
                ? returnUrl
                : Url.Action("Index", "FooterManagement");

            return View(model);
        }

        private static string GetDefaultPageTitle(string? slug)
        {
            return (slug ?? string.Empty).Trim('/') switch
            {
                "gioi-thieu" => "Giới thiệu",
                "co-cau-to-chuc" => "Cơ cấu tổ chức",
                "huong-dan" => "Hướng dẫn sử dụng",
                "lien-he" => "Liên hệ",
                _ => string.Empty
            };
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SitePages.Create")]
        public async Task<IActionResult> Create(
            SitePage model,
            CancellationToken cancellationToken)
        {
            NormalizeModel(model);

            if (!ValidatePage(model))
                return View(model);

            var slugExists = await _db.SitePages
                .AnyAsync(p => p.Slug == model.Slug, cancellationToken);

            if (slugExists)
            {
                ModelState.AddModelError(
                    nameof(model.Slug),
                    "Đường dẫn này đã được sử dụng.");

                return View(model);
            }

            var safeContent = SanitizeContent(model.Content);

            if (!HasReadableContent(safeContent))
            {
                ModelState.AddModelError(
                    nameof(model.Content),
                    "Vui lòng nhập nội dung trang hợp lệ.");

                return View(model);
            }

            var now = DateTime.UtcNow;
            var username = User.Identity?.Name;

            var page = new SitePage
            {
                Title = model.Title,
                Slug = model.Slug,
                Summary = model.Summary,
                Content = safeContent,
                MetaTitle = model.MetaTitle,
                MetaDescription = model.MetaDescription,
                IsPublished = false,
                CreatedAt = now,
                UpdatedAt = now,
                PublishedAt = null,
                CreatedBy = username,
                UpdatedBy = username
            };

            _db.SitePages.Add(page);

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể tạo trang nội dung với slug {Slug}.",
                    model.Slug);

                ModelState.AddModelError(
                    nameof(model.Slug),
                    "Không thể lưu trang. Đường dẫn có thể đã được sử dụng hoặc dữ liệu không hợp lệ.");

                return View(model);
            }

            await LogPageActivityAsync(
                action: "Create",
                page: page,
                oldValues: null,
                newValues: CreatePageAuditSnapshot(page));

            TempData["SuccessMessage"] =
                "Đã tạo trang nội dung dưới dạng bản nháp.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Authorize(Policy = "Permission:SitePages.Edit")]
        public async Task<IActionResult> Edit(
            int id,
            CancellationToken cancellationToken)
        {
            var page = await _db.SitePages
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

            if (page == null)
                return NotFound();

            return View(page);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SitePages.Edit")]
        public async Task<IActionResult> Edit(
            int id,
            SitePage model,
            CancellationToken cancellationToken)
        {
            if (id != model.Id)
                return BadRequest();

            var page = await _db.SitePages
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

            if (page == null)
                return NotFound();

            NormalizeModel(model);

            if (!ValidatePage(model))
                return View(model);

            var slugExists = await _db.SitePages.AnyAsync(
                p => p.Slug == model.Slug && p.Id != id,
                cancellationToken);

            if (slugExists)
            {
                ModelState.AddModelError(
                    nameof(model.Slug),
                    "Đường dẫn này đã được sử dụng.");

                return View(model);
            }

            var safeContent = SanitizeContent(model.Content);

            if (!HasReadableContent(safeContent))
            {
                ModelState.AddModelError(
                    nameof(model.Content),
                    "Vui lòng nhập nội dung trang hợp lệ.");

                return View(model);
            }

            var oldPageValues = CreatePageAuditSnapshot(page);

            page.Title = model.Title;
            page.Slug = model.Slug;
            page.Summary = model.Summary;
            page.Content = safeContent;
            page.MetaTitle = model.MetaTitle;
            page.MetaDescription = model.MetaDescription;
            page.UpdatedAt = DateTime.UtcNow;
            page.UpdatedBy = User.Identity?.Name;

            // Không nhận IsPublished, PublishedAt hoặc CreatedAt
            // từ form chỉnh sửa. Trạng thái hiện có được giữ nguyên.

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể cập nhật trang nội dung ID {PageId}.",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu thay đổi. Hãy kiểm tra dữ liệu và thử lại.");

                return View(model);
            }

            await LogPageActivityAsync(
                action: "Update",
                page: page,
                oldValues: oldPageValues,
                newValues: CreatePageAuditSnapshot(page));

            TempData["SuccessMessage"] = "Đã cập nhật trang nội dung.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:SitePages.Publish")]
        public async Task<IActionResult> TogglePublish(
            int id,
            CancellationToken cancellationToken)
        {
            var page = await _db.SitePages
                .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

            if (page == null)
                return NotFound();

            var oldPageValues = CreatePageAuditSnapshot(page);
            var now = DateTime.UtcNow;
            var willPublish = !page.IsPublished;

            if (willPublish && !HasReadableContent(page.Content))
            {
                TempData["ErrorMessage"] =
                    "Không thể xuất bản trang chưa có nội dung hợp lệ.";

                return RedirectToAction(nameof(Index));
            }

            page.IsPublished = willPublish;
            page.UpdatedAt = now;
            page.UpdatedBy = User.Identity?.Name;

            if (willPublish)
            {
                page.PublishedAt ??= now;
            }

            try
            {
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể thay đổi trạng thái trang ID {PageId}.",
                    id);

                TempData["ErrorMessage"] =
                    "Không thể thay đổi trạng thái trang. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }

            await LogPageActivityAsync(
                action: willPublish ? "Publish" : "Unpublish",
                page: page,
                oldValues: oldPageValues,
                newValues: CreatePageAuditSnapshot(page));

            TempData["SuccessMessage"] = willPublish
                ? "Đã xuất bản trang nội dung."
                : "Đã chuyển trang về bản nháp.";

            return RedirectToAction(nameof(Index));
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxContentImageBytes + 256 * 1024)]
        [Authorize(Policy = "Permission:SitePages.ContentImage.Upload")]
        public async Task<IActionResult> UploadContentImage(
     IFormFile? file,
     CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new
                {
                    message = "Vui lòng chọn ảnh cần tải lên."
                });
            }

            if (file.Length > MaxContentImageBytes)
            {
                return BadRequest(new
                {
                    message = "Ảnh không được vượt quá 5 MB."
                });
            }

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

            var allowedExtensions = new[]
            {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

            if (!allowedExtensions.Contains(extension))
            {
                return BadRequest(new
                {
                    message = "Chỉ chấp nhận ảnh JPG, PNG, GIF hoặc WEBP."
                });
            }

            // Kiểm tra chữ ký thực tế của tệp.
            var header = new byte[12];
            int bytesRead;

            await using (var input = file.OpenReadStream())
            {
                bytesRead = await input.ReadAsync(
                    header.AsMemory(0, header.Length),
                    cancellationToken);
            }

            var isJpeg =
                bytesRead >= 3 &&
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF;

            var isPng =
                bytesRead >= 8 &&
                header[0] == 0x89 &&
                header[1] == 0x50 &&
                header[2] == 0x4E &&
                header[3] == 0x47 &&
                header[4] == 0x0D &&
                header[5] == 0x0A &&
                header[6] == 0x1A &&
                header[7] == 0x0A;

            var isGif =
                bytesRead >= 6 &&
                header[0] == 0x47 &&
                header[1] == 0x49 &&
                header[2] == 0x46 &&
                header[3] == 0x38 &&
                (header[4] == 0x37 || header[4] == 0x39) &&
                header[5] == 0x61;

            var isWebp =
                bytesRead >= 12 &&
                header[0] == 0x52 &&
                header[1] == 0x49 &&
                header[2] == 0x46 &&
                header[3] == 0x46 &&
                header[8] == 0x57 &&
                header[9] == 0x45 &&
                header[10] == 0x42 &&
                header[11] == 0x50;

            var signatureMatchesExtension =
                (isJpeg && (extension == ".jpg" || extension == ".jpeg")) ||
                (isPng && extension == ".png") ||
                (isGif && extension == ".gif") ||
                (isWebp && extension == ".webp");

            if (!signatureMatchesExtension)
            {
                return BadRequest(new
                {
                    message = "Định dạng ảnh không hợp lệ hoặc nội dung tệp không khớp."
                });
            }

            // Lưu ảnh riêng cho module Trang nội dung.
            var webRoot = _environment.WebRootPath;

            if (string.IsNullOrWhiteSpace(webRoot))
            {
                webRoot = Path.Combine(
                    _environment.ContentRootPath,
                    "wwwroot");
            }

            var uploadsRoot = Path.Combine(
                webRoot,
                "uploads",
                "site-pages",
                "content");

            Directory.CreateDirectory(uploadsRoot);

            var safeExtension = extension == ".jpeg" ? ".jpg" : extension;
            var fileName = $"{Guid.NewGuid():N}{safeExtension}";
            var fullPath = Path.Combine(uploadsRoot, fileName);

            try
            {
                await using var output = new FileStream(
                    fullPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    FileOptions.Asynchronous);

                await file.CopyToAsync(output, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }

                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể lưu ảnh nội dung trang.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        message = "Không thể lưu ảnh lên máy chủ. Vui lòng thử lại."
                    });
            }

            // URL tương đối để tương thích với dữ liệu hiện có.
            var imageUrl = $"/uploads/site-pages/content/{fileName}";

            // URL tuyệt đối để frontend ở cổng khác tải được ảnh.
            var absoluteUrl = $"{Request.Scheme}://{Request.Host}{imageUrl}";

            await LogActivitySafelyAsync(new ActivityLogRequest
            {
                UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),
                Action = "UploadContentImage",
                Module = "SitePages",
                Description = $"Tải ảnh nội dung trang lên: {fileName}",
                EntityType = "SitePageImage",
                EntityId = fileName,
                EntityName = fileName,
                NewValues = JsonSerializer.Serialize(new
                {
                    Url = imageUrl,
                    SizeBytes = file.Length,
                    Extension = safeExtension
                }),
                IsSuccess = true
            });

            return Ok(new
            {
                url = imageUrl,
                absoluteUrl
            });
        }

        private static object CreatePageAuditSnapshot(SitePage page)
        {
            var content = page.Content ?? string.Empty;
            var contentHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(content)));

            return new
            {
                page.Id,
                page.Title,
                page.Slug,
                page.Summary,
                page.MetaTitle,
                page.MetaDescription,
                page.IsPublished,
                page.PublishedAt,
                ContentLength = content.Length,
                ContentSha256 = contentHash
            };
        }

        private async Task LogPageActivityAsync(
            string action,
            SitePage page,
            object? oldValues,
            object? newValues)
        {
            await LogActivitySafelyAsync(new ActivityLogRequest
            {
                UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),
                Action = action,
                Module = "SitePages",
                Description = action switch
                {
                    "Create" => $"Tạo trang nội dung '{page.Title}' ({page.Slug}) dưới dạng bản nháp.",
                    "Update" => $"Cập nhật trang nội dung '{page.Title}' ({page.Slug}).",
                    "Publish" => $"Xuất bản trang nội dung '{page.Title}' ({page.Slug}).",
                    "Unpublish" => $"Chuyển trang nội dung '{page.Title}' ({page.Slug}) về bản nháp.",
                    _ => $"Thao tác {action} với trang nội dung '{page.Title}'."
                },
                EntityType = "SitePage",
                EntityId = page.Id.ToString(),
                EntityName = page.Title,
                OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                IsSuccess = true
            });
        }

        private async Task LogActivitySafelyAsync(ActivityLogRequest request)
        {
            try
            {
                await _activityLogService.LogAsync(
                    request,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho module {Module}, action {Action}, entity {EntityId}.",
                    request.Module,
                    request.Action,
                    request.EntityId);
            }
        }

        private static void NormalizeModel(SitePage model)
        {
            model.Title = model.Title?.Trim() ?? string.Empty;
            model.Slug = NormalizeSlug(model.Slug);
            model.Summary = NormalizeOptional(model.Summary);
            model.MetaTitle = NormalizeOptional(model.MetaTitle);
            model.MetaDescription = NormalizeOptional(model.MetaDescription);
        }

        private bool ValidatePage(SitePage model)
        {
            if (string.IsNullOrWhiteSpace(model.Title))
            {
                ModelState.AddModelError(
                    nameof(model.Title),
                    "Vui lòng nhập tiêu đề trang.");
            }

            if (model.Title.Length > 200)
            {
                ModelState.AddModelError(
                    nameof(model.Title),
                    "Tiêu đề không được vượt quá 200 ký tự.");
            }

            if (!IsValidSlug(model.Slug))
            {
                ModelState.AddModelError(
                    nameof(model.Slug),
                    "Slug chỉ được chứa chữ thường không dấu, số và dấu gạch ngang.");
            }

            if (model.Summary?.Length > 1000)
            {
                ModelState.AddModelError(
                    nameof(model.Summary),
                    "Mô tả ngắn không được vượt quá 1.000 ký tự.");
            }

            if (model.MetaTitle?.Length > 300)
            {
                ModelState.AddModelError(
                    nameof(model.MetaTitle),
                    "Tiêu đề SEO không được vượt quá 300 ký tự.");
            }

            if (model.MetaDescription?.Length > 1000)
            {
                ModelState.AddModelError(
                    nameof(model.MetaDescription),
                    "Mô tả SEO không được vượt quá 1.000 ký tự.");
            }

            return ModelState.IsValid;
        }

        private string SanitizeContent(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return string.Empty;

            // Sanitize HTML trước khi lưu DB. Các class căn lề và style hợp lệ
            // đã được whitelist trong constructor nên không bị loại bỏ khi lưu.
            return _htmlSanitizer.Sanitize(content.Trim());
        }

        private static bool HasReadableContent(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
                return false;

            var text = Regex.Replace(html, "<[^>]*>", " ");
            text = System.Net.WebUtility.HtmlDecode(text);
            text = text.Replace('\u00A0', ' ').Trim();

            // Trang chỉ có ảnh cũng được coi là có nội dung.
            return !string.IsNullOrWhiteSpace(text) ||
                   Regex.IsMatch(
                       html,
                       @"<img\b[^>]*\bsrc\s*=\s*['""][^'""]+['""]",
                       RegexOptions.IgnoreCase);
        }

        private static string NormalizeSlug(string? slug)
        {
            return (slug ?? string.Empty)
                .Trim()
                .Trim('/')
                .ToLowerInvariant();
        }

        private static bool IsValidSlug(string slug)
        {
            return !string.IsNullOrWhiteSpace(slug) &&
                   Regex.IsMatch(
                       slug,
                       @"^[a-z0-9]+(?:-[a-z0-9]+)*$");
        }

        private static string? NormalizeOptional(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim();
        }



        [HttpGet]
        [Authorize(Policy = "Permission:SitePages.View")]
        public async Task<IActionResult> Configure(
       string? slug,
       string? returnUrl,
       CancellationToken cancellationToken)
        {
            var normalizedSlug = (slug ?? string.Empty)
                .Trim()
                .Trim('/')
                .ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(normalizedSlug) ||
                !Regex.IsMatch(
                    normalizedSlug,
                    @"^[a-z0-9]+(?:-[a-z0-9]+)*$"))
            {
                return BadRequest("Slug không hợp lệ.");
            }

            // Chỉ cho phép quay về đường dẫn nội bộ.
            var safeReturnUrl = Url.IsLocalUrl(returnUrl)
                ? returnUrl
                : Url.Action(
                    "Index",
                    "FooterManagement");

            var page = await _db.SitePages
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.Slug == normalizedSlug,
                    cancellationToken);

            if (page != null)
            {
                return RedirectToAction(
                    nameof(Edit),
                    new
                    {
                        id = page.Id,
                        returnUrl = safeReturnUrl
                    });
            }

            return RedirectToAction(
                nameof(Create),
                new
                {
                    slug = normalizedSlug,
                    returnUrl = safeReturnUrl
                });
        }



    }
}
