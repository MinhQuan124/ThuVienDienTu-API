using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class SubjectsController : StaffBaseController
    {
        private const int PageSize = 10;

        private readonly AppDbContext _context;
        private readonly ILogger<SubjectsController> _logger;
        private readonly IActivityLogService _activityLogService;

        public SubjectsController(
            AppDbContext context,
            ILogger<SubjectsController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // DANH SÁCH
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Subjects.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            keyword = string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();

            var query = _context.Subjects
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.Name.Contains(keyword) ||
                    (x.Code != null && x.Code.Contains(keyword)));
            }

            query = query
                .OrderBy(x => x.Name)
                .ThenBy(x => x.Id);

            var totalItems = await query.CountAsync(
                cancellationToken);

            var totalPages = (int)Math.Ceiling(
                totalItems / (double)PageSize);

            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var data = await query
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

            ViewBag.Keyword = keyword;
            ViewBag.TotalItems = totalItems;
            ViewBag.TotalPages = totalPages;
            ViewBag.CurrentPage = page;

            return View(data);
        }

        // =========================================================
        // THÊM - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Subjects.Create")]
        public IActionResult Create()
        {
            return View();
        }

        // =========================================================
        // THÊM - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Subjects.Create")]
        public async Task<IActionResult> Create(
            Subject model,
            CancellationToken cancellationToken = default)
        {
            NormalizeSubject(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var normalizedName = model.Name.ToLower();

            // Kiểm tra trùng tên
            var duplicateName = await _context.Subjects
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        !x.IsDeleted &&
                        x.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (duplicateName)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên chủ đề đã tồn tại.");

                return View(model);
            }

            // Kiểm tra trùng mã
            if (!string.IsNullOrWhiteSpace(model.Code))
            {
                var duplicateCode = await _context.Subjects
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            !x.IsDeleted &&
                            x.Code != null &&
                            x.Code == model.Code,
                        cancellationToken);

                if (duplicateCode)
                {
                    ModelState.AddModelError(
                        nameof(model.Code),
                        "Mã chủ đề đã tồn tại.");

                    return View(model);
                }
            }

            model.Id = Guid.NewGuid().ToString();
            model.IsDeleted = false;
            model.CreatedAt = DateTime.UtcNow;
            model.UpdatedAt = null;

            try
            {
                _context.Subjects.Add(model);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogSubjectActivityAsync(
                    action: "Create",
                    subject: model,
                    oldValues: null,
                    newValues: CreateSubjectSnapshot(model));

                TempData["Success"] =
                    "Thêm chủ đề thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi thêm chủ đề {SubjectName}",
                    model.Name);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể thêm chủ đề. Vui lòng thử lại.");

                return View(model);
            }
        }

        // =========================================================
        // SỬA - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Subjects.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest();
            }

            var item = await _context.Subjects
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        !x.IsDeleted,
                    cancellationToken);

            if (item == null)
            {
                return NotFound();
            }

            return View(item);
        }

        // =========================================================
        // SỬA - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Subjects.Edit")]
        public async Task<IActionResult> Edit(
            Subject model,
            CancellationToken cancellationToken = default)
        {
            NormalizeSubject(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var item = await _context.Subjects
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == model.Id &&
                        !x.IsDeleted,
                    cancellationToken);

            if (item == null)
            {
                return NotFound();
            }

            var oldValues = CreateSubjectSnapshot(item);

            var normalizedName = model.Name.ToLower();

            // Kiểm tra trùng tên
            var duplicateName = await _context.Subjects
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        x.Id != model.Id &&
                        !x.IsDeleted &&
                        x.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (duplicateName)
            {
                ModelState.AddModelError(
                    nameof(model.Name),
                    "Tên chủ đề đã tồn tại.");

                return View(model);
            }

            // Kiểm tra trùng mã
            if (!string.IsNullOrWhiteSpace(model.Code))
            {
                var duplicateCode = await _context.Subjects
                    .AsNoTracking()
                    .AnyAsync(
                        x =>
                            x.Id != model.Id &&
                            !x.IsDeleted &&
                            x.Code != null &&
                            x.Code == model.Code,
                        cancellationToken);

                if (duplicateCode)
                {
                    ModelState.AddModelError(
                        nameof(model.Code),
                        "Mã chủ đề đã tồn tại.");

                    return View(model);
                }
            }

            item.Name = model.Name;
            item.Code = model.Code;
            item.Description = model.Description;
            item.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogSubjectActivityAsync(
                    action: "Update",
                    subject: item,
                    oldValues: oldValues,
                    newValues: CreateSubjectSnapshot(item));

                TempData["Success"] =
                    "Cập nhật chủ đề thành công.";

                return RedirectToAction(
                    nameof(Edit),
                    new { id = item.Id });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi cập nhật chủ đề {SubjectId}",
                    model.Id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật chủ đề. Vui lòng thử lại.");

                return View(model);
            }
        }

        // =========================================================
        // XÓA - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Subjects.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest();
            }

            var item = await _context.Subjects
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        !x.IsDeleted,
                    cancellationToken);

            if (item == null)
            {
                return NotFound();
            }

            // Đếm số tài liệu đang sử dụng chủ đề
            var bookCount = await _context.BookSubjects
                .AsNoTracking()
                .CountAsync(
                    x => x.SubjectId == id,
                    cancellationToken);

            ViewBag.BookCount = bookCount;

            return View(item);
        }

        // =========================================================
        // XÓA - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Subjects.Delete")]
        public async Task<IActionResult> DeleteConfirmed(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest();
            }

            var item = await _context.Subjects
                .FirstOrDefaultAsync(
                    x =>
                        x.Id == id &&
                        !x.IsDeleted,
                    cancellationToken);

            if (item == null)
            {
                return NotFound();
            }

            // Không cho xóa nếu chủ đề đang được tài liệu sử dụng
            var isUsed = await _context.BookSubjects
                .AsNoTracking()
                .AnyAsync(
                    x => x.SubjectId == id,
                    cancellationToken);

            if (isUsed)
            {
                TempData["Error"] =
                    "Không thể xóa vì chủ đề đang được sử dụng bởi tài liệu.";

                return RedirectToAction(nameof(Index));
            }

            var oldValues = CreateSubjectSnapshot(item);

            // Soft delete
            item.IsDeleted = true;
            item.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogSubjectActivityAsync(
                    action: "Delete",
                    subject: item,
                    oldValues: oldValues,
                    newValues: CreateSubjectSnapshot(item));

                TempData["Success"] =
                    "Xóa chủ đề thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi xóa chủ đề {SubjectId}",
                    id);

                TempData["Error"] =
                    "Không thể xóa chủ đề. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }
        }

        // =========================================================
        // THÊM NHANH - AJAX
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Subjects.Create")]
        public async Task<IActionResult> CreateQuick(
            [FromBody] Subject model,
            CancellationToken cancellationToken = default)
        {
            if (model == null ||
                string.IsNullOrWhiteSpace(model.Name))
            {
                return BadRequest(new
                {
                    message = "Tên chủ đề không hợp lệ."
                });
            }

            NormalizeSubject(model);

            if (model.Name.Length > 255)
            {
                return BadRequest(new
                {
                    message =
                        "Tên chủ đề không được vượt quá 255 ký tự."
                });
            }

            var normalizedName = model.Name.ToLower();

            var exists = await _context.Subjects
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        !x.IsDeleted &&
                        x.Name.ToLower() == normalizedName,
                    cancellationToken);

            if (exists)
            {
                return BadRequest(new
                {
                    message = "Chủ đề đã tồn tại."
                });
            }

            var item = new Subject
            {
                Id = Guid.NewGuid().ToString(),
                Name = model.Name,
                Description = model.Description,
                Code = model.Code,
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = null
            };

            try
            {
                _context.Subjects.Add(item);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogSubjectActivityAsync(
                    action: "CreateQuick",
                    subject: item,
                    oldValues: null,
                    newValues: CreateSubjectSnapshot(item));

                return Json(new
                {
                    id = item.Id,
                    name = item.Name
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi tạo nhanh chủ đề {SubjectName}",
                    model.Name);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        message =
                            "Không thể thêm chủ đề. Vui lòng thử lại."
                    });
            }
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private static object CreateSubjectSnapshot(Subject subject)
        {
            return new
            {
                subject.Id,
                subject.Name,
                subject.Code,
                subject.Description,
                subject.IsDeleted,
                subject.CreatedAt,
                subject.UpdatedAt
            };
        }

        private async Task LogSubjectActivityAsync(
            string action,
            Subject subject,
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
                        Module = "Subjects",
                        Description = action switch
                        {
                            "Create" => $"Thêm chủ đề: {subject.Name}",
                            "CreateQuick" => $"Thêm nhanh chủ đề: {subject.Name}",
                            "Update" => $"Cập nhật chủ đề: {subject.Name}",
                            "Delete" => $"Xóa chủ đề: {subject.Name}",
                            _ => $"Thao tác {action} với chủ đề: {subject.Name}"
                        },
                        EntityType = "Subject",
                        EntityId = subject.Id,
                        EntityName = subject.Name,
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
                // Không để lỗi ghi nhật ký ảnh hưởng đến nghiệp vụ chính.
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho chủ đề {SubjectId}",
                    subject.Id);
            }
        }

        // =========================================================
        // CHUẨN HÓA DỮ LIỆU
        // =========================================================

        private static void NormalizeSubject(
            Subject subject)
        {
            subject.Name =
                subject.Name?.Trim()
                ?? string.Empty;

            subject.Code =
                string.IsNullOrWhiteSpace(subject.Code)
                    ? null
                    : subject.Code.Trim();

            subject.Description =
                string.IsNullOrWhiteSpace(subject.Description)
                    ? null
                    : subject.Description.Trim();
        }
    }
}