using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class PublishersController : StaffBaseController
    {
        private const int PageSize = 10;

        private readonly AppDbContext _context;
        private readonly ILogger<PublishersController> _logger;
        private readonly IActivityLogService _activityLogService;

        public PublishersController(
            AppDbContext context,
            ILogger<PublishersController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // INDEX
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Publishers.View")]
        public async Task<IActionResult> Index(
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            var totalItems = await _context.Publishers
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

            var data = await _context.Publishers
                .AsNoTracking()
                .Include(p => p.Books)
                .OrderBy(p => p.Name)
                .ThenBy(p => p.Id)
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

        [HttpGet]
        [Authorize(Policy = "Permission:Publishers.View")]
        public async Task<IActionResult> Details(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var publisher = await _context.Publishers
                .AsNoTracking()
                .Include(p => p.Books)
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);

            if (publisher is null)
            {
                return NotFound();
            }

            return View(publisher);
        }

        // =========================================================
        // CREATE - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Publishers.Create")]
        public IActionResult Create()
        {
            return View();
        }

        // =========================================================
        // CREATE - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Publishers.Create")]
        public async Task<IActionResult> Create(
            Publisher model,
            CancellationToken cancellationToken = default)
        {
            NormalizePublisher(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var normalizedName =
                model.Name.ToLower();

            var nameExists = await _context.Publishers
                .AsNoTracking()
                .AnyAsync(
                    p => p.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên nhà xuất bản đã tồn tại trong hệ thống.");

                return View(model);
            }

            try
            {
                model.Id = Guid.NewGuid().ToString();

                model.CreatedAt =
                    DateTime.UtcNow;

                model.UpdatedAt = null;

                _context.Publishers.Add(model);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogPublisherActivityAsync(
                    "Create",
                    model,
                    null,
                    GetPublisherSnapshot(model),
                    "Thêm nhà xuất bản");

                TempData["Success"] =
                    "Thêm nhà xuất bản thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB khi thêm nhà xuất bản {PublisherName}.",
                    model.Name);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể thêm nhà xuất bản. Vui lòng kiểm tra lại dữ liệu.");

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi thêm nhà xuất bản {PublisherName}.",
                    model.Name);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể thêm nhà xuất bản. Vui lòng thử lại.");

                return View(model);
            }
        }

        // =========================================================
        // EDIT - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Publishers.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var publisher = await _context.Publishers
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);

            if (publisher is null)
            {
                return NotFound();
            }

            return View(publisher);
        }

        // =========================================================
        // EDIT - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Publishers.Edit")]
        public async Task<IActionResult> Edit(
            Publisher model,
            CancellationToken cancellationToken = default)
        {
            NormalizePublisher(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (string.IsNullOrWhiteSpace(model.Id))
            {
                return NotFound();
            }

            var existing = await _context.Publishers
                .FirstOrDefaultAsync(
                    p => p.Id == model.Id,
                    cancellationToken);

            if (existing is null)
            {
                TempData["Error"] =
                    "Không tìm thấy nhà xuất bản.";

                return RedirectToAction(nameof(Index));
            }

            var oldValues = GetPublisherSnapshot(existing);

            var normalizedName =
                model.Name.ToLower();

            var nameExists = await _context.Publishers
                .AsNoTracking()
                .AnyAsync(
                    p =>
                        p.Id != model.Id &&
                        p.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên nhà xuất bản đã tồn tại trong hệ thống.");

                return View(model);
            }

            try
            {
                existing.Name =
                    model.Name;

                existing.Code =
                    model.Code;

                existing.Address =
                    model.Address;

                existing.City =
                    model.City;

                existing.Country =
                    model.Country;

                existing.Website =
                    model.Website;

                existing.UpdatedAt =
                    DateTime.UtcNow;

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogPublisherActivityAsync(
                    "Update",
                    existing,
                    oldValues,
                    GetPublisherSnapshot(existing),
                    "Cập nhật thông tin nhà xuất bản");

                TempData["Success"] =
                    "Cập nhật nhà xuất bản thành công.";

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
                    "Lỗi DB khi cập nhật nhà xuất bản {PublisherId}.",
                    model.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật nhà xuất bản. Vui lòng thử lại.");

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi cập nhật nhà xuất bản {PublisherId}.",
                    model.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật nhà xuất bản. Vui lòng thử lại.");

                return View(model);
            }
        }

        // =========================================================
        // DELETE - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Publishers.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var publisher = await _context.Publishers
                .AsNoTracking()
                .Include(p => p.Books)
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);

            if (publisher is null)
            {
                return NotFound();
            }

            return View(publisher);
        }

        // =========================================================
        // DELETE - POST
        // =========================================================

        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Publishers.Delete")]
        public async Task<IActionResult> DeleteConfirmed(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            var publisher = await _context.Publishers
                .FirstOrDefaultAsync(
                    p => p.Id == id,
                    cancellationToken);

            if (publisher is null)
            {
                TempData["Error"] =
                    "Không tìm thấy nhà xuất bản.";

                return RedirectToAction(nameof(Index));
            }

            var hasBooks = await _context.Entry(publisher)
                .Collection(p => p.Books)
                .Query()
                .AnyAsync(cancellationToken);

            if (hasBooks)
            {
                TempData["Error"] =
                    "Không thể xóa nhà xuất bản vì nhà xuất bản này đang được sử dụng bởi tài liệu.";

                return RedirectToAction(nameof(Index));
            }

            try
            {
                _context.Publishers.Remove(publisher);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogPublisherActivityAsync(
                    "Delete",
                    publisher,
                    GetPublisherSnapshot(publisher),
                    null,
                    "Xóa nhà xuất bản");

                TempData["Success"] =
                    "Xóa nhà xuất bản thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể xóa nhà xuất bản {PublisherId} do ràng buộc dữ liệu.",
                    id);

                TempData["Error"] =
                    "Không thể xóa nhà xuất bản vì dữ liệu đang được sử dụng.";

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi xóa nhà xuất bản {PublisherId}.",
                    id);

                TempData["Error"] =
                    "Không thể xóa nhà xuất bản. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }
        }

        // =========================================================
        // CREATE AJAX
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Publishers.Create")]
        public async Task<IActionResult> CreateAjax(
            [FromBody] Publisher publisher,
            CancellationToken cancellationToken = default)
        {
            if (publisher is null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ."
                });
            }

            NormalizePublisher(publisher);

            if (string.IsNullOrWhiteSpace(publisher.Name))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Tên nhà xuất bản là bắt buộc."
                });
            }

            if (publisher.Name.Length > 255)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên nhà xuất bản không được vượt quá 255 ký tự."
                });
            }

            var normalizedName =
                publisher.Name.ToLower();

            var nameExists = await _context.Publishers
                .AsNoTracking()
                .AnyAsync(
                    p => p.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Tên nhà xuất bản đã tồn tại trong hệ thống."
                });
            }

            try
            {
                publisher.Id =
                    Guid.NewGuid().ToString();

                publisher.CreatedAt =
                    DateTime.UtcNow;

                publisher.UpdatedAt =
                    null;

                _context.Publishers.Add(publisher);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogPublisherActivityAsync(
                    "Create",
                    publisher,
                    null,
                    GetPublisherSnapshot(publisher),
                    "Tạo nhanh nhà xuất bản (AJAX)");

                return Json(new
                {
                    success = true,
                    id = publisher.Id,
                    name = publisher.Name
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB CreateAjax Publisher {PublisherName}.",
                    publisher.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm nhà xuất bản."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi CreateAjax Publisher {PublisherName}.",
                    publisher.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm nhà xuất bản."
                    });
            }
        }

        // =========================================================
        // CREATE QUICK
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Publishers.Create")]
        public async Task<IActionResult> CreateQuick(
            [FromBody] Publisher publisher,
            CancellationToken cancellationToken = default)
        {
            if (publisher is null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Dữ liệu không hợp lệ."
                });
            }

            NormalizePublisher(publisher);

            if (string.IsNullOrWhiteSpace(publisher.Name))
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên nhà xuất bản là bắt buộc."
                });
            }

            if (publisher.Name.Length > 255)
            {
                return BadRequest(new
                {
                    success = false,
                    message =
                        "Tên nhà xuất bản không được vượt quá 255 ký tự."
                });
            }

            var normalizedName =
                publisher.Name.ToLower();

            var nameExists = await _context.Publishers
                .AsNoTracking()
                .AnyAsync(
                    p => p.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (nameExists)
            {
                return Conflict(new
                {
                    success = false,
                    message =
                        "Tên nhà xuất bản đã tồn tại trong hệ thống."
                });
            }

            try
            {
                publisher.Id =
                    Guid.NewGuid().ToString();

                publisher.CreatedAt =
                    DateTime.UtcNow;

                publisher.UpdatedAt =
                    null;

                _context.Publishers.Add(publisher);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogPublisherActivityAsync(
                    "Create",
                    publisher,
                    null,
                    GetPublisherSnapshot(publisher),
                    "Tạo nhanh nhà xuất bản");

                await LogPublisherActivityAsync(
                    "Create",
                    publisher,
                    null,
                    GetPublisherSnapshot(publisher),
                    "Tạo nhanh nhà xuất bản");

                return Json(new
                {
                    success = true,
                    id = publisher.Id,
                    name = publisher.Name
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi DB CreateQuick Publisher {PublisherName}.",
                    publisher.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm nhà xuất bản."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi CreateQuick Publisher {PublisherName}.",
                    publisher.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể thêm nhà xuất bản."
                    });
            }
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private static object GetPublisherSnapshot(Publisher publisher)
        {
            return new
            {
                publisher.Id,
                publisher.Name,
                publisher.Code,
                publisher.Address,
                publisher.City,
                publisher.Country,
                publisher.Website,
                publisher.CreatedAt,
                publisher.UpdatedAt
            };
        }

        private async Task LogPublisherActivityAsync(
            string action,
            Publisher publisher,
            object? oldValues,
            object? newValues,
            string description)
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
                        Module = "Publishers",
                        Description = description,
                        EntityType = nameof(Publisher),
                        EntityId = publisher.Id,
                        EntityName = publisher.Name,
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
                // Ghi nhật ký thất bại không được làm ảnh hưởng nghiệp vụ chính.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho nhà xuất bản {PublisherId}. Action: {Action}",
                    publisher.Id,
                    action);
            }
        }

        // =========================================================
        // NORMALIZE
        // =========================================================

        private static void NormalizePublisher(
            Publisher publisher)
        {
            publisher.Name =
                publisher.Name?.Trim()
                ?? string.Empty;

            publisher.Code =
                string.IsNullOrWhiteSpace(publisher.Code)
                    ? null
                    : publisher.Code.Trim();

            publisher.Address =
                string.IsNullOrWhiteSpace(publisher.Address)
                    ? null
                    : publisher.Address.Trim();

            publisher.City =
                string.IsNullOrWhiteSpace(publisher.City)
                    ? null
                    : publisher.City.Trim();

            publisher.Country =
                string.IsNullOrWhiteSpace(publisher.Country)
                    ? null
                    : publisher.Country.Trim();

            publisher.Website =
                string.IsNullOrWhiteSpace(publisher.Website)
                    ? null
                    : publisher.Website.Trim();
        }
    }
}