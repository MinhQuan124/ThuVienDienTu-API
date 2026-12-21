
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.News;
using ThuVienDienTuApi.Models.DTOs.News;
using ThuVienDienTuApi.Models.ViewModels.News;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class NewsCategoriesAdminController : StaffBaseController
    {
        private const int DefaultPageSize = 20;
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;

        private readonly AppDbContext _context;
        private readonly ILogger<NewsCategoriesAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        public NewsCategoriesAdminController(
            AppDbContext context,
            ILogger<NewsCategoriesAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // GET: /NewsCategoriesAdmin
        [HttpGet]
        [Authorize(Policy = "Permission:NewsCategories.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            int page = 1,
            int pageSize = DefaultPageSize,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, MinPageSize, MaxPageSize);

            keyword = string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();

            var query = _context.NewsCategories
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.Name.Contains(keyword) ||
                    x.Slug.Contains(keyword));
            }

            var totalItems = await query.CountAsync(cancellationToken);

            var totalPages = (int)Math.Ceiling(
                totalItems / (double)pageSize);

            // Đảm bảo trang hiện tại không vượt quá số trang thực tế.
            page = Math.Min(page, Math.Max(1, totalPages));

            // Ép kiểu long trước phép nhân để tránh tràn số nguyên.
            var skip = (long)(page - 1) * pageSize;

            var categories = await query
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Skip((int)skip)
                .Take(pageSize)
                .Select(x => new NewsCategoryDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive
                })
                .ToListAsync(cancellationToken);

            ViewBag.Keyword = keyword;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalItems = totalItems;
            ViewBag.TotalPages = totalPages;

            return View(categories);
        }

        // GET: /NewsCategoriesAdmin/Create
        [HttpGet]
        [Authorize(Policy = "Permission:NewsCategories.Create")]
        public IActionResult Create()
        {
            return View(new NewsCategoryFormViewModel
            {
                IsActive = true,
                SortOrder = 0
            });
        }

        // POST: /NewsCategoriesAdmin/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:NewsCategories.Create")]
        public async Task<IActionResult> Create(
            NewsCategoryFormViewModel model,
            CancellationToken cancellationToken = default)
        {
            NormalizeModel(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var slug = GenerateSlug(
                string.IsNullOrWhiteSpace(model.Slug)
                    ? model.Name
                    : model.Slug);

            if (string.IsNullOrWhiteSpace(slug))
            {
                ModelState.AddModelError(
                    nameof(model.Slug),
                    "Không thể tạo đường dẫn từ tên danh mục.");

                return View(model);
            }

            // Kiểm tra trùng trước khi lưu.
            if (await IsDuplicateAsync(
                    model.Name,
                    slug,
                    null,
                    cancellationToken))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tên hoặc đường dẫn danh mục đã tồn tại.");

                return View(model);
            }

            var now = DateTime.UtcNow;

            var category = new NewsCategory
            {
                Id = Guid.NewGuid().ToString(),
                Name = model.Name,
                Slug = slug,
                Description = NormalizeOptional(model.Description),
                SortOrder = model.SortOrder,
                IsActive = model.IsActive,
                IsDeleted = false,
                CreatedAt = now
            };

            try
            {
                _context.NewsCategories.Add(category);

                await _context.SaveChangesAsync(cancellationToken);

                await LogCategoryActivityAsync(
                    "Create",
                    category,
                    oldValues: null,
                    newValues: new
                    {
                        category.Name,
                        category.Slug,
                        category.Description,
                        category.SortOrder,
                        category.IsActive,
                        category.IsDeleted
                    });

                TempData["Success"] =
                    "Thêm danh mục tin tức thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể tạo danh mục tin tức. CategoryName: {CategoryName}",
                    model.Name);

                // Một yêu cầu khác có thể đã tạo danh mục cùng lúc.
                if (await IsDuplicateAsync(
                        model.Name,
                        slug,
                        null,
                        cancellationToken))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Tên hoặc đường dẫn danh mục đã được sử dụng.");
                }
                else
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Không thể lưu danh mục. Vui lòng kiểm tra dữ liệu và thử lại.");
                }

                return View(model);
            }
        }

        // GET: /NewsCategoriesAdmin/Edit/{id}
        [HttpGet]
        [Authorize(Policy = "Permission:NewsCategories.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest();
            }

            id = id.Trim();

            var category = await _context.NewsCategories
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id && !x.IsDeleted,
                    cancellationToken);

            if (category == null)
            {
                return NotFound();
            }

            var model = new NewsCategoryFormViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Slug = category.Slug,
                Description = category.Description,
                SortOrder = category.SortOrder,
                IsActive = category.IsActive
            };

            return View(model);
        }

        // POST: /NewsCategoriesAdmin/Edit/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:NewsCategories.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            NewsCategoryFormViewModel model,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id) ||
                !string.Equals(
                    id.Trim(),
                    model.Id?.Trim(),
                    StringComparison.Ordinal))
            {
                return BadRequest();
            }

            id = id.Trim();

            NormalizeModel(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var category = await _context.NewsCategories
                .FirstOrDefaultAsync(
                    x => x.Id == id && !x.IsDeleted,
                    cancellationToken);

            if (category == null)
            {
                return NotFound();
            }

            var slug = GenerateSlug(
                string.IsNullOrWhiteSpace(model.Slug)
                    ? model.Name
                    : model.Slug);

            if (string.IsNullOrWhiteSpace(slug))
            {
                ModelState.AddModelError(
                    nameof(model.Slug),
                    "Không thể tạo đường dẫn từ tên danh mục.");

                return View(model);
            }

            if (await IsDuplicateAsync(
                    model.Name,
                    slug,
                    id,
                    cancellationToken))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Tên hoặc đường dẫn danh mục đã được sử dụng.");

                return View(model);
            }

            var oldValues = new
            {
                category.Name,
                category.Slug,
                category.Description,
                category.SortOrder,
                category.IsActive
            };

            category.Name = model.Name;
            category.Slug = slug;
            category.Description = NormalizeOptional(model.Description);
            category.SortOrder = model.SortOrder;
            category.IsActive = model.IsActive;
            category.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                await LogCategoryActivityAsync(
                    "Update",
                    category,
                    oldValues,
                    new
                    {
                        category.Name,
                        category.Slug,
                        category.Description,
                        category.SortOrder,
                        category.IsActive
                    });

                TempData["Success"] =
                    "Cập nhật danh mục tin tức thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể cập nhật danh mục {CategoryId}.",
                    id);

                if (await IsDuplicateAsync(
                        model.Name,
                        slug,
                        id,
                        cancellationToken))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Tên hoặc đường dẫn danh mục đã được sử dụng.");
                }
                else
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Không thể cập nhật danh mục. Vui lòng thử lại.");
                }

                return View(model);
            }
        }

        // POST: /NewsCategoriesAdmin/Delete/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:NewsCategories.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest();
            }

            id = id.Trim();

            var category = await _context.NewsCategories
                .FirstOrDefaultAsync(
                    x => x.Id == id && !x.IsDeleted,
                    cancellationToken);

            if (category == null)
            {
                TempData["Error"] =
                    "Danh mục không tồn tại hoặc đã bị xóa.";

                return RedirectToAction(nameof(Index));
            }

            var hasArticles = await _context.NewsArticles
                .AnyAsync(
                    x => x.CategoryId == id && !x.IsDeleted,
                    cancellationToken);

            if (hasArticles)
            {
                TempData["Error"] =
                    "Không thể xóa danh mục đang có bài viết. " +
                    "Hãy chuyển bài viết sang danh mục khác trước.";

                return RedirectToAction(nameof(Index));
            }

            var oldValues = new
            {
                category.Name,
                category.Slug,
                category.Description,
                category.SortOrder,
                category.IsActive,
                category.IsDeleted
            };

            category.IsDeleted = true;
            category.DeletedAt = DateTime.UtcNow;
            category.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                await LogCategoryActivityAsync(
                    "Delete",
                    category,
                    oldValues,
                    new
                    {
                        category.IsDeleted,
                        category.DeletedAt,
                        category.UpdatedAt
                    });

                TempData["Success"] = "Đã xóa danh mục tin tức.";
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể xóa danh mục {CategoryId}.",
                    id);

                TempData["Error"] =
                    "Không thể xóa danh mục lúc này. " +
                    "Có thể danh mục đang được sử dụng. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task LogCategoryActivityAsync(
            string action,
            NewsCategory category,
            object? oldValues,
            object? newValues)
        {
            try
            {
                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                            ?? User.FindFirstValue("sub")
                            ?? User.FindFirstValue("userId")
                            ?? User.FindFirstValue("UserId"),
                        UserName = User.Identity?.Name,
                        FullName = User.FindFirstValue("FullName"),
                        UserRole = User.FindFirstValue(ClaimTypes.Role),

                        Action = action,
                        Module = "NewsCategories",
                        Description = action switch
                        {
                            "Create" => $"Tạo danh mục tin tức: {category.Name}",
                            "Update" => $"Cập nhật danh mục tin tức: {category.Name}",
                            "Delete" => $"Xóa mềm danh mục tin tức: {category.Name}",
                            _ => $"Thay đổi danh mục tin tức: {category.Name}"
                        },

                        EntityType = "NewsCategory",
                        EntityId = category.Id,
                        EntityName = category.Name,

                        OldValues = oldValues == null
                            ? null
                            : JsonSerializer.Serialize(oldValues),
                        NewValues = newValues == null
                            ? null
                            : JsonSerializer.Serialize(newValues),

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho danh mục tin tức {CategoryId}.",
                    category.Id);
            }
        }

        private async Task<bool> IsDuplicateAsync(
            string name,
            string slug,
            string? excludeId,
            CancellationToken cancellationToken)
        {
            var normalizedName = name.Trim();

            /*
             * Hiện tại kiểm tra trùng trên các danh mục chưa xóa mềm.
             * Cần thống nhất điều kiện này với unique index thực tế
             * trong cấu hình EF Core và SQL Server.
             */
            return await _context.NewsCategories
                .AsNoTracking()
                .AnyAsync(
                    x => !x.IsDeleted &&
                         (excludeId == null || x.Id != excludeId) &&
                         (x.Name == normalizedName || x.Slug == slug),
                    cancellationToken);
        }

        private static void NormalizeModel(
            NewsCategoryFormViewModel model)
        {
            model.Name = model.Name?.Trim() ?? string.Empty;
            model.Slug = model.Slug?.Trim() ?? string.Empty;
            model.Description = NormalizeOptional(model.Description);
        }

        private static string? NormalizeOptional(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim();
        }

        private static string GenerateSlug(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var normalized = value.Trim()
                .ToLowerInvariant()
                .Normalize(NormalizationForm.FormD);

            var builder = new StringBuilder();

            foreach (var character in normalized)
            {
                var category =
                    CharUnicodeInfo.GetUnicodeCategory(character);

                if (category != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(character);
                }
            }

            var result = builder.ToString()
                .Normalize(NormalizationForm.FormC)
                .Replace('đ', 'd');

            result = Regex.Replace(result, @"[^a-z0-9]+", "-");
            result = result.Trim('-');

            return result.Length > 300
                ? result[..300].TrimEnd('-')
                : result;
        }
    }
}
