using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Forum;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class ForumCategoriesAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ForumCategoriesAdminController> _logger;
        private readonly IActivityLogService _activityLogService;

        public ForumCategoriesAdminController(
            AppDbContext context,
            ILogger<ForumCategoriesAdminController> logger,
            IActivityLogService activityLogService)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _activityLogService = activityLogService ?? throw new ArgumentNullException(nameof(activityLogService));
        }


        private async Task LogCategoryActivityAsync(
            string action,
            string description,
            ForumCategory category,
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
                        Module = "ForumCategories",
                        Description = description,

                        EntityType = "ForumCategory",
                        EntityId = category.Id,
                        EntityName = category.Name,

                        OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                        NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),

                        IsSuccess = true
                    },
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Nhật ký thất bại không được làm ảnh hưởng nghiệp vụ chính.
                _logger.LogError(ex, "Không thể ghi nhật ký hoạt động danh mục diễn đàn {CategoryId}.", category.Id);
            }
        }

        private static object GetCategorySnapshot(ForumCategory category) => new
        {
            category.Name,
            category.Description,
            category.Order,
            category.ParentId,
            category.IsDeleted,
            category.IsHidden,
            category.IsLocked
        };

        // =============================
        // DANH SÁCH CATEGORY
        // =============================
        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Categories.View")]
        public async Task<IActionResult> Index(CancellationToken cancellationToken = default)
        {
            var categories = await _context.ForumCategories
                .AsNoTracking()
                .Include(c => c.Parent)
                .Include(c => c.Topics)
                .OrderBy(c => c.ParentId)
                .ThenBy(c => c.Order)
                .ToListAsync(cancellationToken);

            return View(categories);
        }

        // =============================
        // CREATE
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.Create")]
        public async Task<IActionResult> Create(
            [FromBody] CategoryRequest? request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Name))
                return BadRequest(new { success = false, message = "Tên danh mục là bắt buộc." });

            var name = request.Name.Trim();
            if (name.Length > 200)
                return BadRequest(new { success = false, message = "Tên danh mục không được vượt quá 200 ký tự." });

            if (!string.IsNullOrWhiteSpace(request.ParentId))
            {
                var parentExists = await _context.ForumCategories
                    .AnyAsync(c => c.Id == request.ParentId && !c.IsDeleted, cancellationToken);
                if (!parentExists)
                    return BadRequest(new { success = false, message = "Danh mục cha không tồn tại hoặc đã bị xóa." });
            }

            var category = new ForumCategory
            {
                Name = name,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Order = request.Order,
                ParentId = string.IsNullOrWhiteSpace(request.ParentId) ? null : request.ParentId
            };

            try
            {
                _context.ForumCategories.Add(category);
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "Create",
                    "Tạo danh mục diễn đàn.",
                    category,
                    newValues: GetCategorySnapshot(category));
                return Json(new { success = true, id = category.Id });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể tạo danh mục diễn đàn {CategoryName}.", name);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể tạo danh mục. Vui lòng thử lại." });
            }
        }

        // =============================
        // EDIT
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.Edit")]
        public async Task<IActionResult> Edit(
            [FromBody] CategoryRequest? request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Id))
                return BadRequest(new { success = false, message = "Dữ liệu danh mục không hợp lệ." });

            if (string.IsNullOrWhiteSpace(request.Name))
                return BadRequest(new { success = false, message = "Tên danh mục là bắt buộc." });

            var name = request.Name.Trim();
            if (name.Length > 200)
                return BadRequest(new { success = false, message = "Tên danh mục không được vượt quá 200 ký tự." });

            var category = await _context.ForumCategories
                .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

            if (category == null)
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            var parentId = string.IsNullOrWhiteSpace(request.ParentId) ? null : request.ParentId.Trim();
            if (parentId != null)
            {
                if (parentId == category.Id)
                    return BadRequest(new { success = false, message = "Danh mục không thể là danh mục cha của chính nó." });

                var parentExists = await _context.ForumCategories
                    .AnyAsync(c => c.Id == parentId && !c.IsDeleted, cancellationToken);
                if (!parentExists)
                    return BadRequest(new { success = false, message = "Danh mục cha không tồn tại hoặc đã bị xóa." });
            }

            var oldValues = GetCategorySnapshot(category);

            category.Name = name;
            category.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            category.Order = request.Order;
            category.ParentId = parentId;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "Update",
                    "Cập nhật danh mục diễn đàn.",
                    category,
                    oldValues,
                    GetCategorySnapshot(category));
                return Json(new { success = true });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể cập nhật danh mục diễn đàn {CategoryId}.", request.Id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể cập nhật danh mục. Vui lòng thử lại." });
            }
        }

        // =============================
        // SOFT DELETE
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.Delete")]
        public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { success = false, message = "Thiếu mã danh mục." });

            var category = await _context.ForumCategories
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

            if (category == null)
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            if (category.IsDeleted)
                return BadRequest(new { success = false, message = "Danh mục đã bị xóa trước đó." });

            var oldValues = GetCategorySnapshot(category);
            category.IsDeleted = true;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "Delete",
                    "Chuyển danh mục diễn đàn sang trạng thái đã xóa (soft delete).",
                    category,
                    oldValues,
                    GetCategorySnapshot(category));
                return Json(new { success = true });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể vô hiệu hóa danh mục diễn đàn {CategoryId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể xóa danh mục. Vui lòng thử lại." });
            }
        }

        // =============================
        // RESTORE
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.Restore")]
        public async Task<IActionResult> Restore(string id, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { success = false, message = "Thiếu mã danh mục." });

            var category = await _context.ForumCategories
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

            if (category == null)
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            if (!category.IsDeleted)
                return BadRequest(new { success = false, message = "Danh mục hiện không ở trạng thái đã xóa." });

            var oldValues = GetCategorySnapshot(category);
            category.IsDeleted = false;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "Restore",
                    "Khôi phục danh mục diễn đàn.",
                    category,
                    oldValues,
                    GetCategorySnapshot(category));
                return Json(new { success = true });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể khôi phục danh mục diễn đàn {CategoryId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể khôi phục danh mục. Vui lòng thử lại." });
            }
        }

        // =============================
        // HIDE / SHOW
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.Hide")]
        public async Task<IActionResult> ToggleHidden(string id, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { success = false, message = "Thiếu mã danh mục." });

            var category = await _context.ForumCategories
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

            if (category == null)
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            var oldValues = GetCategorySnapshot(category);
            category.IsHidden = !category.IsHidden;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "ToggleHidden",
                    category.IsHidden ? "Ẩn danh mục diễn đàn." : "Hiển thị danh mục diễn đàn.",
                    category,
                    oldValues,
                    GetCategorySnapshot(category));
                return Json(new { success = true, hidden = category.IsHidden });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể đổi trạng thái hiển thị danh mục diễn đàn {CategoryId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể đổi trạng thái hiển thị." });
            }
        }

        // =============================
        // LOCK / UNLOCK
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.Lock")]
        public async Task<IActionResult> ToggleLock(string id, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { success = false, message = "Thiếu mã danh mục." });

            var category = await _context.ForumCategories
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

            if (category == null)
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            var oldValues = GetCategorySnapshot(category);
            category.IsLocked = !category.IsLocked;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "ToggleLock",
                    category.IsLocked ? "Khóa danh mục diễn đàn." : "Mở khóa danh mục diễn đàn.",
                    category,
                    oldValues,
                    GetCategorySnapshot(category));
                return Json(new { success = true, locked = category.IsLocked });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể đổi trạng thái khóa danh mục diễn đàn {CategoryId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể đổi trạng thái khóa danh mục." });
            }
        }

        // =============================
        // PERMANENT DELETE
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Forum.Categories.PermanentDelete")]
        public async Task<IActionResult> PermanentDelete(string id, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest(new { success = false, message = "Thiếu mã danh mục." });

            var category = await _context.ForumCategories
                .Include(c => c.Topics)
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

            if (category == null)
                return NotFound(new { success = false, message = "Không tìm thấy danh mục." });

            if (category.Topics.Any())
                return BadRequest(new { success = false, message = "Danh mục vẫn có chủ đề nên không thể xóa vĩnh viễn." });

            var oldValues = GetCategorySnapshot(category);

            try
            {
                _context.ForumCategories.Remove(category);
                await _context.SaveChangesAsync(cancellationToken);
                await LogCategoryActivityAsync(
                    "PermanentDelete",
                    "Xóa vĩnh viễn danh mục diễn đàn.",
                    category,
                    oldValues);
                return Json(new { success = true });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể xóa vĩnh viễn danh mục diễn đàn {CategoryId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { success = false, message = "Không thể xóa vĩnh viễn danh mục." });
            }
        }
    }

    // DTO nhận dữ liệu từ JS
    public class CategoryRequest
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }
        public int Order { get; set; }
        public string? ParentId { get; set; }
    }
}
