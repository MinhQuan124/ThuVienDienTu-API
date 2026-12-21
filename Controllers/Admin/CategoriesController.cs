using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class CategoriesController : StaffBaseController
    {
        private const int PageSize = 10;

        private readonly AppDbContext _context;
        private readonly ILogger<CategoriesController> _logger;
        private readonly IActivityLogService _activityLogService;

        public CategoriesController(
            AppDbContext context,
            ILogger<CategoriesController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogCategoryActivityAsync(
            string action,
            string description,
            Category category,
            object? oldValues = null,
            object? newValues = null)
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

                        Action = action,
                        Module = "Categories",
                        Description = description,

                        EntityType = "Category",
                        EntityId = category.Id,
                        EntityName = category.Name,

                        OldValues = oldValues,
                        NewValues = newValues,

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Lỗi ghi nhật ký không được làm hỏng nghiệp vụ chính.
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký hoạt động {Action} cho thể loại ID {CategoryId}",
                    action,
                    category.Id);
            }
        }

        // =========================================================
        // INDEX
        // =========================================================

        [Authorize(Policy = "Permission:Categories.View")]
        [HttpGet]
        public async Task<IActionResult> Index(
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            var totalItems = await _context.Categories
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

            var data = await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .ThenBy(c => c.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;
            ViewBag.PageSize = PageSize;

            return View(data);
        }


        // =========================================================
        // DETAILS
        // =========================================================

        [Authorize(Policy = "Permission:Categories.View")]
        [HttpGet]
        public async Task<IActionResult> Details(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var category = await _context.Categories
                .AsNoTracking()
                .Include(c => c.Books)
                .FirstOrDefaultAsync(
                    c => c.Id == id,
                    cancellationToken);

            if (category is null)
            {
                return NotFound();
            }

            return View(category);
        }


        // =========================================================
        // CREATE - GET
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Create")]
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }


        // =========================================================
        // CREATE - POST
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Category model,
            CancellationToken cancellationToken = default)
        {
            NormalizeCategory(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var normalizedName =
                model.Name.ToLower();

            var nameExists = await _context.Categories
                .AsNoTracking()
                .AnyAsync(
                    c => c.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên thể loại đã tồn tại trong hệ thống.");

                return View(model);
            }

            try
            {
                model.Id = Guid.NewGuid().ToString();
                model.CreatedAt = DateTime.UtcNow;
                model.UpdatedAt = null;

                _context.Categories.Add(model);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogCategoryActivityAsync(
                    "Create",
                    $"Thêm thể loại \"{model.Name}\".",
                    model,
                    newValues: new
                    {
                        model.Name,
                        model.Description,
                        model.CreatedAt
                    });

                TempData["Success"] =
                    "Thêm thể loại thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB khi thêm thể loại {CategoryName}.",
                    model.Name);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể thêm thể loại vì dữ liệu đang có vấn đề. Vui lòng thử lại.");

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi thêm thể loại {CategoryName}.",
                    model.Name);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể thêm thể loại. Vui lòng thử lại.");

                return View(model);
            }
        }


        // =========================================================
        // EDIT - GET
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Edit")]
        [HttpGet]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var category = await _context.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    c => c.Id == id,
                    cancellationToken);

            if (category is null)
            {
                return NotFound();
            }

            return View(category);
        }


        // =========================================================
        // EDIT - POST
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            Category model,
            CancellationToken cancellationToken = default)
        {
            NormalizeCategory(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.Id))
            {
                return NotFound();
            }

            var existing = await _context.Categories
                .FirstOrDefaultAsync(
                    c => c.Id == model.Id,
                    cancellationToken);

            if (existing is null)
            {
                TempData["Error"] =
                    "Không tìm thấy thể loại.";

                return RedirectToAction(nameof(Index));
            }

            var normalizedName =
                model.Name.ToLower();

            var nameExists = await _context.Categories
                .AsNoTracking()
                .AnyAsync(
                    c =>
                        c.Id != model.Id &&
                        c.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên thể loại đã tồn tại trong hệ thống.");

                return View(model);
            }

            var oldValues = new
            {
                existing.Name,
                existing.Description,
                existing.UpdatedAt
            };

            try
            {
                existing.Name = model.Name;
                existing.Description = model.Description;
                existing.UpdatedAt = DateTime.UtcNow;

                // Không cần _context.Update(existing)
                // vì existing đang được EF Core tracking.

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogCategoryActivityAsync(
                    "Update",
                    $"Cập nhật thể loại \"{existing.Name}\".",
                    existing,
                    oldValues,
                    new
                    {
                        existing.Name,
                        existing.Description,
                        existing.UpdatedAt
                    });

                TempData["Success"] =
                    "Cập nhật thể loại thành công.";

                return RedirectToAction(
                    nameof(Edit),
                    new
                    {
                        id = existing.Id
                    });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB khi cập nhật thể loại {CategoryId}.",
                    model.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật thể loại. Vui lòng thử lại.");

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi cập nhật thể loại {CategoryId}.",
                    model.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật thể loại. Vui lòng thử lại.");

                return View(model);
            }
        }


        // =========================================================
        // DELETE - GET
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Delete")]
        [HttpGet]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var category = await _context.Categories
                .AsNoTracking()
                .Include(c => c.Books)
                .FirstOrDefaultAsync(
                    c => c.Id == id,
                    cancellationToken);

            if (category is null)
            {
                return NotFound();
            }

            return View(category);
        }


        // =========================================================
        // DELETE - POST
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Delete")]
        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var category = await _context.Categories
                .FirstOrDefaultAsync(
                    c => c.Id == id,
                    cancellationToken);

            if (category is null)
            {
                TempData["Error"] =
                    "Không tìm thấy thể loại.";

                return RedirectToAction(nameof(Index));
            }

            // =====================================================
            // KIỂM TRA CATEGORY ĐANG ĐƯỢC SỬ DỤNG
            // =====================================================

            var hasBooks = await _context.Entry(category)
                .Collection(c => c.Books)
                .Query()
                .AnyAsync(cancellationToken);

            if (hasBooks)
            {
                TempData["Error"] =
                    "Không thể xóa thể loại vì thể loại này đang được sử dụng bởi tài liệu.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                var deletedValues = new
                {
                    category.Name,
                    category.Description,
                    category.CreatedAt,
                    category.UpdatedAt
                };

                _context.Categories.Remove(category);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogCategoryActivityAsync(
                    "Delete",
                    $"Xóa thể loại \"{category.Name}\".",
                    category,
                    oldValues: deletedValues);

                TempData["Success"] =
                    "Xóa thể loại thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể xóa thể loại {CategoryId} do ràng buộc dữ liệu.",
                    id);

                TempData["Error"] =
                    "Không thể xóa thể loại vì dữ liệu đang được sử dụng.";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi xóa thể loại {CategoryId}.",
                    id);

                TempData["Error"] =
                    "Không thể xóa thể loại. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }
        }


        // =========================================================
        // CREATE AJAX
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAjax(
            [FromBody] Category category,
            CancellationToken cancellationToken = default)
        {
            if (category is null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ."
                });
            }

            NormalizeCategory(category);

            if (string.IsNullOrWhiteSpace(category.Name))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Tên thể loại là bắt buộc."
                });
            }

            if (category.Name.Length > 255)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên thể loại không được vượt quá 255 ký tự."
                });
            }

            var normalizedName =
                category.Name.ToLower();

            var nameExists = await _context.Categories
                .AsNoTracking()
                .AnyAsync(
                    c => c.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Tên thể loại đã tồn tại trong hệ thống."
                });
            }

            try
            {
                category.Id =
                    Guid.NewGuid().ToString();

                category.CreatedAt =
                    DateTime.UtcNow;

                category.UpdatedAt =
                    null;

                _context.Categories.Add(category);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogCategoryActivityAsync(
                    "Create",
                    $"Thêm thể loại bằng AJAX \"{category.Name}\".",
                    category,
                    newValues: new
                    {
                        category.Name,
                        category.Description,
                        category.CreatedAt
                    });

                return Json(new
                {
                    success = true,
                    id = category.Id,
                    name = category.Name
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB CreateAjax Category {CategoryName}.",
                    category.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm thể loại."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi CreateAjax Category {CategoryName}.",
                    category.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm thể loại."
                    });
            }
        }


        // =========================================================
        // QUICK CREATE
        // =========================================================

        [Authorize(Policy = "Permission:Categories.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateQuick(
            [FromBody] Category category,
            CancellationToken cancellationToken = default)
        {
            if (category is null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ."
                });
            }

            NormalizeCategory(category);

            if (string.IsNullOrWhiteSpace(category.Name))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Tên thể loại là bắt buộc."
                });
            }

            if (category.Name.Length > 255)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên thể loại không được vượt quá 255 ký tự."
                });
            }

            var normalizedName =
                category.Name.ToLower();

            var nameExists = await _context.Categories
                .AsNoTracking()
                .AnyAsync(
                    c => c.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Tên thể loại đã tồn tại trong hệ thống."
                });
            }

            try
            {
                category.Id =
                    Guid.NewGuid().ToString();

                category.CreatedAt =
                    DateTime.UtcNow;

                category.UpdatedAt =
                    null;

                _context.Categories.Add(category);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogCategoryActivityAsync(
                    "Create",
                    $"Thêm nhanh thể loại \"{category.Name}\".",
                    category,
                    newValues: new
                    {
                        category.Name,
                        category.Description,
                        category.CreatedAt
                    });

                return Json(new
                {
                    success = true,
                    id = category.Id,
                    name = category.Name
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB CreateQuick Category {CategoryName}.",
                    category.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm thể loại."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi CreateQuick Category {CategoryName}.",
                    category.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm thể loại."
                    });
            }
        }


        // =========================================================
        // HELPERS
        // =========================================================

        private static void NormalizeCategory(
            Category category)
        {
            category.Name =
                category.Name?.Trim()
                ?? string.Empty;

            category.Description =
                string.IsNullOrWhiteSpace(
                    category.Description)
                    ? null
                    : category.Description.Trim();
        }
    }
}