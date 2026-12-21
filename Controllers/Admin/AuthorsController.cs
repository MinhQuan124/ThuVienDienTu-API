using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using System.Security.Claims;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Quản lý tác giả trong khu vực quản trị.
    ///
    /// Quyền:
    /// - Admin
    /// - Staff
    ///
    /// Chức năng:
    /// - Danh sách tác giả
    /// - Thêm tác giả
    /// - Thêm nhanh tác giả
    /// - Chỉnh sửa tác giả
    /// - Xem chi tiết
    /// - Xóa tác giả
    /// - Upload / thay đổi ảnh đại diện
    /// </summary>
    public class AuthorsController : StaffBaseController
    {
        private const int PageSize = 10;

        private const long MaxAvatarSize = 5 * 1024 * 1024;

        private const string AuthorUploadFolder =
            "uploads/authors";

        private static readonly HashSet<string>
            AllowedAvatarExtensions =
                new(StringComparer.OrdinalIgnoreCase)
                {
                    ".jpg",
                    ".jpeg",
                    ".png",
                    ".webp"
                };

        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<AuthorsController> _logger;
        private readonly IActivityLogService _activityLogService;

        public AuthorsController(
     AppDbContext context,
     IWebHostEnvironment environment,
     ILogger<AuthorsController> logger,
     IActivityLogService activityLogService)
        {
            _context = context;
            _environment = environment;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogAuthorActivityAsync(
            string action,
            string description,
            Author author,
            object? oldValues = null,
            object? newValues = null,
            CancellationToken cancellationToken = default)
        {
            await _activityLogService.LogAsync(new ActivityLogRequest
            {
                UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),

                Action = action,
                Module = "Authors",
                Description = description,

                EntityType = "Author",
                EntityId = author.Id,
                EntityName = author.Name,

                OldValues = oldValues,
                NewValues = newValues,

                IsSuccess = true
            }, cancellationToken);
        }


        // =========================================================
        // INDEX
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Authors.View")]
        public async Task<IActionResult> Index(
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            var totalItems = await _context.Authors
                .AsNoTracking()
                .CountAsync(cancellationToken);

            var totalPages =
                totalItems == 0
                    ? 0
                    : (int)Math.Ceiling(
                        totalItems / (double)PageSize);

            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var data = await _context.Authors
                .AsNoTracking()
                .Include(a => a.Books)
                .OrderBy(a => a.Name)
                .ThenBy(a => a.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

            ViewBag.TotalItems = totalItems;
            ViewBag.TotalPages = totalPages;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = PageSize;

            return View(data);
        }


        // =========================================================
        // CREATE
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Authors.Create")]
        public IActionResult Create()
        {
            return View();
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Authors.Create")]
        public async Task<IActionResult> Create(
            Author model,
            IFormFile? AvatarFile,
            CancellationToken cancellationToken = default)
        {
            NormalizeAuthorModel(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var nameExists = await _context.Authors
                .AsNoTracking()
                .AnyAsync(
                    a => a.Name.ToLower() == model.Name.ToLower(),
                    cancellationToken);

            if (nameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên tác giả đã tồn tại trong hệ thống.");

                return View(model);
            }

            string? uploadedAvatar = null;

            try
            {
                if (AvatarFile is not null &&
                    AvatarFile.Length > 0)
                {
                    uploadedAvatar =
                        await SaveAvatarAsync(
                            AvatarFile,
                            cancellationToken);
                }

                model.Id =
                    Guid.NewGuid().ToString();

                model.CreatedAt =
                    DateTime.UtcNow;

                model.UpdatedAt = null;

                model.Slug =
                    await GenerateUniqueSlugAsync(
                        model.Name,
                        null,
                        cancellationToken);

                model.Avatar =
                    uploadedAvatar;

                _context.Authors.Add(model);

                await _context.SaveChangesAsync(
     cancellationToken);

                await LogAuthorActivityAsync(
                    "Create",
                    $"Đã tạo tác giả \"{model.Name}\".",
                    model,
                    newValues: new
                    {
                        model.Name,
                        model.AlternativeName,
                        model.Bio,
                        model.BirthYear,
                        model.DeathYear,
                        model.Nationality,
                        model.Avatar
                    },
                    cancellationToken: cancellationToken);

                TempData["Success"] =
                    "Thêm tác giả thành công.";

                return RedirectToAction(
                    nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Dữ liệu avatar không hợp lệ khi tạo tác giả.");

                if (!string.IsNullOrWhiteSpace(uploadedAvatar))
                {
                    DeleteAvatarFile(uploadedAvatar);
                }

                ModelState.AddModelError(
                    nameof(AvatarFile),
                    ex.Message);

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi tạo tác giả {AuthorName}.",
                    model.Name);

                if (!string.IsNullOrWhiteSpace(uploadedAvatar))
                {
                    DeleteAvatarFile(uploadedAvatar);
                }

                TempData["Error"] =
                    "Không thể thêm tác giả. Vui lòng thử lại.";

                return View(model);
            }
        }


        // =========================================================
        // CREATE AJAX
        // =========================================================
        //
        // Giữ endpoint hiện tại để tương thích frontend.
        // Không nhận Avatar qua AJAX này.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Authors.Create")]
        public async Task<IActionResult> CreateAjax(
            [FromBody] Author author,
            CancellationToken cancellationToken = default)
        {
            if (author is null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ."
                });
            }

            NormalizeAuthorModel(author);

            if (string.IsNullOrWhiteSpace(author.Name))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Tên tác giả là bắt buộc."
                });
            }

            if (author.Name.Length > 255)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên tác giả không được vượt quá 255 ký tự."
                });
            }

            var nameExists = await _context.Authors
                .AsNoTracking()
                .AnyAsync(
                    a => a.Name.ToLower() ==
                         author.Name.ToLower(),
                    cancellationToken);

            if (nameExists)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Tên tác giả đã tồn tại trong hệ thống."
                });
            }

            try
            {
                author.Id =
                    Guid.NewGuid().ToString();

                author.CreatedAt =
                    DateTime.UtcNow;

                author.UpdatedAt = null;

                author.Avatar = null;

                author.Slug =
                    await GenerateUniqueSlugAsync(
                        author.Name,
                        null,
                        cancellationToken);

                _context.Authors.Add(author);

                await _context.SaveChangesAsync(
      cancellationToken);

                await LogAuthorActivityAsync(
                    "Create",
                    $"Đã tạo nhanh tác giả \"{author.Name}\".",
                    author,
                    newValues: new
                    {
                        author.Name,
                        author.Slug
                    },
                    cancellationToken: cancellationToken);

                return Json(new
                {
                    success = true,
                    id = author.Id,
                    name = author.Name
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi CreateAjax tác giả {AuthorName}.",
                    author.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm tác giả."
                    });
            }
        }


        // =========================================================
        // EDIT - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Authors.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var author = await _context.Authors
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == id,
                    cancellationToken);

            if (author is null)
            {
                return NotFound();
            }

            return View(author);
        }


        // =========================================================
        // EDIT - POST
        // =========================================================


        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Authors.Edit")]
        public async Task<IActionResult> Edit(
            Author model,
            IFormFile? AvatarFile,
            CancellationToken cancellationToken = default)
        {
            NormalizeAuthorModel(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.Id))
            {
                return NotFound();
            }

            var existing = await _context.Authors
                .FirstOrDefaultAsync(
                    a => a.Id == model.Id,
                    cancellationToken);

            if (existing is null)
            {
                TempData["Error"] =
                    "Không tìm thấy tác giả.";

                return RedirectToAction(nameof(Index));
            }

            var nameExists = await _context.Authors
                .AsNoTracking()
                .AnyAsync(
                    a =>
                        a.Id != model.Id &&
                        a.Name.ToLower() == model.Name.ToLower(),
                    cancellationToken);

            if (nameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên tác giả đã tồn tại trong hệ thống.");

                return View(model);
            }

            var oldAvatar = existing.Avatar;

            // Chụp lại dữ liệu cũ trước khi thay đổi.
            var oldValues = new
            {
                existing.Name,
                existing.AlternativeName,
                existing.Bio,
                existing.BirthYear,
                existing.DeathYear,
                existing.Nationality,
                existing.Avatar
            };

            string? newAvatar = null;

            try
            {
                // Cập nhật thông tin tác giả.
                existing.Name = model.Name;
                existing.AlternativeName = model.AlternativeName;
                existing.Bio = model.Bio;
                existing.BirthYear = model.BirthYear;
                existing.DeathYear = model.DeathYear;
                existing.Nationality = model.Nationality;

                existing.Slug = await GenerateUniqueSlugAsync(
                    model.Name,
                    existing.Id,
                    cancellationToken);

                existing.UpdatedAt = DateTime.UtcNow;

                // Upload avatar mới nếu người dùng chọn ảnh.
                if (AvatarFile is not null && AvatarFile.Length > 0)
                {
                    newAvatar = await SaveAvatarAsync(
                        AvatarFile,
                        cancellationToken);

                    existing.Avatar = newAvatar;
                }

                // EF Core đang tracking existing nên không cần Update().
                // Lưu DB trước khi ghi nhật ký.
                await _context.SaveChangesAsync(cancellationToken);

                // Ghi nhật ký sau khi cập nhật DB thành công.
                await LogAuthorActivityAsync(
                    "Update",
                    $"Đã cập nhật thông tin tác giả \"{existing.Name}\".",
                    existing,
                    oldValues: oldValues,
                    newValues: new
                    {
                        existing.Name,
                        existing.AlternativeName,
                        existing.Bio,
                        existing.BirthYear,
                        existing.DeathYear,
                        existing.Nationality,
                        existing.Avatar
                    },
                    cancellationToken: cancellationToken);

                // Chỉ xóa avatar cũ sau khi DB đã lưu thành công.
                if (!string.IsNullOrWhiteSpace(newAvatar) &&
                    !string.IsNullOrWhiteSpace(oldAvatar) &&
                    !string.Equals(
                        oldAvatar,
                        newAvatar,
                        StringComparison.OrdinalIgnoreCase))
                {
                    DeleteAvatarFile(oldAvatar);
                }

                TempData["Success"] =
                    "Cập nhật tác giả thành công.";

                return RedirectToAction(
                    nameof(Edit),
                    new
                    {
                        id = existing.Id
                    });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Avatar không hợp lệ khi cập nhật tác giả {AuthorId}.",
                    model.Id);

                if (!string.IsNullOrWhiteSpace(newAvatar))
                {
                    DeleteAvatarFile(newAvatar);
                }

                ModelState.AddModelError(
                    nameof(AvatarFile),
                    ex.Message);

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi cập nhật tác giả {AuthorId}.",
                    model.Id);

                if (!string.IsNullOrWhiteSpace(newAvatar))
                {
                    DeleteAvatarFile(newAvatar);
                }

                TempData["Error"] =
                    "Không thể cập nhật tác giả. Vui lòng thử lại.";

                return View(model);
            }
        }



        // =========================================================
        // DELETE - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Authors.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var author = await _context.Authors
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    a => a.Id == id,
                    cancellationToken);

            if (author is null)
            {
                return NotFound();
            }

            return View(author);
        }


        // =========================================================
        // DELETE - POST
        // =========================================================

        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Authors.Delete")]
        public async Task<IActionResult> DeleteConfirmed(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var author = await _context.Authors
                .FirstOrDefaultAsync(
                    a => a.Id == id,
                    cancellationToken);

            if (author is null)
            {
                TempData["Error"] =
                    "Không tìm thấy tác giả.";

                return RedirectToAction(
                    nameof(Index));
            }

            // -----------------------------------------------------
            // Không cho xóa tác giả đang được sách sử dụng.
            //
            // Dùng navigation query để không cần phụ thuộc trực tiếp
            // vào tên khóa ngoại trong Book.
            // -----------------------------------------------------

            var hasBooks = await _context.Entry(author)
                .Collection(a => a.Books)
                .Query()
                .AnyAsync(cancellationToken);

            if (hasBooks)
            {
                TempData["Error"] =
                    "Không thể xóa tác giả vì tác giả đang được sử dụng bởi tài liệu.";

                return RedirectToAction(
                    nameof(Index));
            }

            var avatar = author.Avatar;

            var oldValues = new
            {
                author.Name,
                author.Slug,
                author.AlternativeName,
                author.Nationality,
                author.Avatar
            };

            try
            {
                _context.Authors.Remove(author);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogAuthorActivityAsync(
    "Delete",
    $"Đã xóa tác giả \"{author.Name}\".",
    author,
    oldValues: oldValues,
    cancellationToken: cancellationToken);

                if (!string.IsNullOrWhiteSpace(avatar))
                {
                    DeleteAvatarFile(avatar);
                }

                TempData["Success"] =
                    "Xóa tác giả thành công.";

                return RedirectToAction(
                    nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể xóa tác giả {AuthorId} do ràng buộc dữ liệu.",
                    id);

                TempData["Error"] =
                    "Không thể xóa tác giả vì dữ liệu đang được sử dụng.";

                return RedirectToAction(
                    nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi xóa tác giả {AuthorId}.",
                    id);

                TempData["Error"] =
                    "Không thể xóa tác giả. Vui lòng thử lại.";

                return RedirectToAction(
                    nameof(Index));
            }
        }


        // =========================================================
        // DELETE AJAX
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Authors.Delete")]
        public async Task<IActionResult> DeleteAjax(
            [FromBody] string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã tác giả không hợp lệ."
                });
            }

            var author = await _context.Authors
                .FirstOrDefaultAsync(
                    a => a.Id == id,
                    cancellationToken);

            if (author is null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tác giả."
                });
            }

            var hasBooks = await _context.Entry(author)
                .Collection(a => a.Books)
                .Query()
                .AnyAsync(cancellationToken);

            if (hasBooks)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Không thể xóa tác giả vì tác giả đang được sử dụng bởi tài liệu."
                });
            }

            var avatar = author.Avatar;

            var oldValues = new
            {
                author.Name,
                author.Slug,
                author.AlternativeName,
                author.Nationality,
                author.Avatar
            };

            try
            {
                _context.Authors.Remove(author);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogAuthorActivityAsync(
    "Delete",
    $"Đã xóa tác giả \"{author.Name}\" bằng thao tác AJAX.",
    author,
    oldValues: oldValues,
    cancellationToken: cancellationToken);

                if (!string.IsNullOrWhiteSpace(avatar))
                {
                    DeleteAvatarFile(avatar);
                }

                return Json(new
                {
                    success = true,
                    message = "Xóa tác giả thành công."
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể DeleteAjax tác giả {AuthorId}.",
                    id);

                return Conflict(new
                {
                    success = false,
                    message =
                        "Không thể xóa tác giả vì dữ liệu đang được sử dụng."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DeleteAjax tác giả {AuthorId}.",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể xóa tác giả."
                    });
            }
        }


        // =========================================================
        // DETAILS
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Authors.View")]
        public async Task<IActionResult> Details(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var author = await _context.Authors
                .AsNoTracking()
                .Include(a => a.Books)
                .FirstOrDefaultAsync(
                    a => a.Id == id,
                    cancellationToken);

            if (author is null)
            {
                return NotFound();
            }

            return View(author);
        }


        // =========================================================
        // CREATE QUICK AJAX
        // =========================================================
        //
        // Giữ endpoint để tương thích frontend hiện tại.
        // Không nhận các field không cần thiết từ client.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Authors.Create")]
        public async Task<IActionResult> CreateQuick(
            [FromBody] Author author,
            CancellationToken cancellationToken = default)
        {
            if (author is null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ."
                });
            }

            NormalizeAuthorModel(author);

            if (string.IsNullOrWhiteSpace(author.Name))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Tên tác giả là bắt buộc."
                });
            }

            if (author.Name.Length > 255)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên tác giả không được vượt quá 255 ký tự."
                });
            }

            var nameExists = await _context.Authors
                .AsNoTracking()
                .AnyAsync(
                    a => a.Name.ToLower() ==
                         author.Name.ToLower(),
                    cancellationToken);

            if (nameExists)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Tên tác giả đã tồn tại trong hệ thống."
                });
            }

            try
            {
                author.Id =
                    Guid.NewGuid().ToString();

                author.CreatedAt =
                    DateTime.UtcNow;

                author.UpdatedAt = null;

                author.Avatar = null;

                author.AlternativeName = null;
                author.Bio = null;
                author.BirthYear = null;
                author.DeathYear = null;
                author.Nationality = null;

                author.Slug =
                    await GenerateUniqueSlugAsync(
                        author.Name,
                        null,
                        cancellationToken);

                _context.Authors.Add(author);

                await _context.SaveChangesAsync(
      cancellationToken);

                await LogAuthorActivityAsync(
                    "Create",
                    $"Đã tạo nhanh tác giả \"{author.Name}\".",
                    author,
                    newValues: new
                    {
                        author.Name,
                        author.Slug
                    },
                    cancellationToken: cancellationToken);

                return Json(new
                {
                    success = true,
                    id = author.Id,
                    name = author.Name
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi CreateQuick tác giả {AuthorName}.",
                    author.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm tác giả."
                    });
            }
        }


        // =========================================================
        // HELPER - NORMALIZE MODEL
        // =========================================================

        private static void NormalizeAuthorModel(
            Author author)
        {
            author.Name =
                author.Name?.Trim() ??
                string.Empty;

            author.AlternativeName =
                string.IsNullOrWhiteSpace(
                    author.AlternativeName)
                    ? null
                    : author.AlternativeName.Trim();

            author.Bio =
                string.IsNullOrWhiteSpace(author.Bio)
                    ? null
                    : author.Bio.Trim();

            author.BirthYear =
                string.IsNullOrWhiteSpace(
                    author.BirthYear)
                    ? null
                    : author.BirthYear.Trim();

            author.DeathYear =
                string.IsNullOrWhiteSpace(
                    author.DeathYear)
                    ? null
                    : author.DeathYear.Trim();

            author.Nationality =
                string.IsNullOrWhiteSpace(
                    author.Nationality)
                    ? null
                    : author.Nationality.Trim();
        }


        // =========================================================
        // HELPER - GENERATE UNIQUE SLUG
        // =========================================================

        private async Task<string> GenerateUniqueSlugAsync(
            string name,
            string? currentId,
            CancellationToken cancellationToken)
        {
            var baseSlug =
                GenerateSlug(name);

            if (string.IsNullOrWhiteSpace(baseSlug))
            {
                baseSlug =
                    "tac-gia";
            }

            var slug =
                baseSlug;

            var suffix = 2;

            while (await _context.Authors
                .AsNoTracking()
                .AnyAsync(
                    a =>
                        a.Slug == slug &&
                        a.Id != currentId,
                    cancellationToken))
            {
                slug =
                    $"{baseSlug}-{suffix}";

                suffix++;
            }

            return slug;
        }


        // =========================================================
        // HELPER - SLUG
        // =========================================================

        private static string GenerateSlug(
            string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var normalized =
                value.Trim().ToLowerInvariant();

            normalized =
                normalized.Normalize(
                    NormalizationForm.FormD);

            var builder =
                new StringBuilder();

            foreach (var character in normalized)
            {
                var unicodeCategory =
                    CharUnicodeInfo.GetUnicodeCategory(
                        character);

                if (unicodeCategory ==
                    UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                }
                else
                {
                    builder.Append('-');
                }
            }

            var slug =
                builder.ToString();

            while (slug.Contains("--"))
            {
                slug =
                    slug.Replace(
                        "--",
                        "-");
            }

            return slug.Trim('-');
        }


        // =========================================================
        // HELPER - SAVE AVATAR
        // =========================================================

        private async Task<string> SaveAvatarAsync(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            if (file.Length <= 0)
            {
                throw new InvalidOperationException(
                    "Ảnh tải lên không hợp lệ.");
            }

            if (file.Length > MaxAvatarSize)
            {
                throw new InvalidOperationException(
                    "Ảnh đại diện không được vượt quá 5 MB.");
            }

            var originalExtension =
                Path.GetExtension(
                    file.FileName);

            if (string.IsNullOrWhiteSpace(
                originalExtension))
            {
                throw new InvalidOperationException(
                    "Không xác định được định dạng ảnh.");
            }

            originalExtension =
                originalExtension.ToLowerInvariant();

            if (!AllowedAvatarExtensions.Contains(
                originalExtension))
            {
                throw new InvalidOperationException(
                    "Chỉ hỗ trợ ảnh JPG, JPEG, PNG hoặc WEBP.");
            }

            var detectedExtension =
                await DetectImageExtensionAsync(
                    file,
                    cancellationToken);

            if (detectedExtension is null)
            {
                throw new InvalidOperationException(
                    "File tải lên không phải là ảnh hợp lệ.");
            }

            var webRootPath =
                _environment.WebRootPath;

            if (string.IsNullOrWhiteSpace(
                webRootPath))
            {
                throw new InvalidOperationException(
                    "Không xác định được thư mục wwwroot.");
            }

            var uploadDirectory =
                Path.Combine(
                    webRootPath,
                    AuthorUploadFolder);

            Directory.CreateDirectory(
                uploadDirectory);

            var fileName =
                $"{Guid.NewGuid():N}{detectedExtension}";

            var physicalPath =
                Path.Combine(
                    uploadDirectory,
                    fileName);

            await using var stream =
                new FileStream(
                    physicalPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    64 * 1024,
                    useAsync: true);

            await file.CopyToAsync(
                stream,
                cancellationToken);

            return
                "/" +
                AuthorUploadFolder.Replace(
                    '\\',
                    '/') +
                "/" +
                fileName;
        }


        // =========================================================
        // HELPER - DETECT IMAGE TYPE
        // =========================================================

        private static async Task<string?> DetectImageExtensionAsync(
            IFormFile file,
            CancellationToken cancellationToken)
        {
            await using var stream =
                file.OpenReadStream();

            var header =
                new byte[12];

            var bytesRead =
                await stream.ReadAsync(
                    header.AsMemory(
                        0,
                        header.Length),
                    cancellationToken);

            if (bytesRead < 8)
            {
                return null;
            }

            // -----------------------------------------------------
            // JPEG
            // FF D8 FF
            // -----------------------------------------------------

            if (
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF)
            {
                return ".jpg";
            }

            // -----------------------------------------------------
            // PNG
            // 89 50 4E 47 0D 0A 1A 0A
            // -----------------------------------------------------

            if (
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

            // -----------------------------------------------------
            // WEBP
            // RIFF .... WEBP
            // -----------------------------------------------------

            if (
                bytesRead >= 12 &&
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


        // =========================================================
        // HELPER - DELETE AVATAR
        // =========================================================

        private void DeleteAvatarFile(
            string? avatarPath)
        {
            if (string.IsNullOrWhiteSpace(
                avatarPath))
            {
                return;
            }

            try
            {
                const string prefix =
                    "/uploads/authors/";

                var normalizedPath =
                    avatarPath.Trim();

                if (!normalizedPath.StartsWith(
                    prefix,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                var relativePath =
                    normalizedPath
                        .TrimStart('/')
                        .Replace(
                            '/',
                            Path.DirectorySeparatorChar);

                var webRootPath =
                    _environment.WebRootPath;

                if (string.IsNullOrWhiteSpace(
                    webRootPath))
                {
                    return;
                }

                var fullPath =
                    Path.GetFullPath(
                        Path.Combine(
                            webRootPath,
                            relativePath));

                var authorsDirectory =
                    Path.GetFullPath(
                        Path.Combine(
                            webRootPath,
                            AuthorUploadFolder));

                if (!authorsDirectory.EndsWith(
                    Path.DirectorySeparatorChar))
                {
                    authorsDirectory +=
                        Path.DirectorySeparatorChar;
                }

                if (!fullPath.StartsWith(
                    authorsDirectory,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (System.IO.File.Exists(
                    fullPath))
                {
                    System.IO.File.Delete(
                        fullPath);
                }
            }
            catch (Exception ex)
            {
                // Không làm hỏng nghiệp vụ DB chỉ vì
                // xóa file vật lý thất bại.
                _logger.LogWarning(
                    ex,
                    "Không thể xóa avatar {AvatarPath}.",
                    avatarPath);
            }
        }
    }
}