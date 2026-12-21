
using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.ContentModeration;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class BannedWordsManagementController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<BannedWordsManagementController> _logger;
        private readonly IActivityLogService _activityLogService;

        private const int DefaultPageSize = 20;
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;
        private const int MaxWordLength = 200;

        public BannedWordsManagementController(
            AppDbContext context,
            ILogger<BannedWordsManagementController> logger,
            IActivityLogService activityLogService)
        {
            _context = context
                ?? throw new ArgumentNullException(nameof(context));

            _logger = logger
                ?? throw new ArgumentNullException(nameof(logger));

            _activityLogService = activityLogService
                ?? throw new ArgumentNullException(nameof(activityLogService));
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogBannedWordActivityAsync(
            string action,
            string description,
            BannedWord model,
            object? oldValues = null,
            object? newValues = null,
            CancellationToken cancellationToken = default)
        {
            await _activityLogService.LogAsync(
                new ActivityLogRequest
                {
                    UserId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                    UserName = User.Identity?.Name,
                    FullName = User.FindFirstValue("FullName"),
                    UserRole = User.FindFirstValue(ClaimTypes.Role),

                    Action = action,
                    Module = "BannedWords",
                    Description = description,

                    EntityType = "BannedWord",
                    EntityId = model.Id.ToString(),
                    EntityName = model.Word,

                    OldValues = oldValues,
                    NewValues = newValues,

                    IsSuccess = true
                },
                cancellationToken);
        }

        // =========================================================
        // DANH SÁCH TỪ NGỮ KIỂM DUYỆT
        // GET: /BannedWordsManagement
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:BannedWords.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            int page = 1,
            int pageSize = DefaultPageSize,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize);

            keyword = keyword?.Trim();

            // Chỉ chấp nhận các giá trị trạng thái hợp lệ.
            if (!string.IsNullOrWhiteSpace(status) &&
                status != "active" &&
                status != "inactive")
            {
                status = null;
            }

            var query = _context.BannedWords
                .AsNoTracking()
                .AsQueryable();

            // Tìm kiếm theo từ ngữ.
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.Word.Contains(keyword));
            }

            // Lọc theo trạng thái.
            if (status == "active")
            {
                query = query.Where(x => x.IsActive);
            }
            else if (status == "inactive")
            {
                query = query.Where(x => !x.IsActive);
            }

            // Tổng số từ phù hợp điều kiện tìm kiếm.
            var total = await query.CountAsync(cancellationToken);

            var totalPages = total == 0
                ? 0
                : (int)Math.Ceiling(total / (double)pageSize);

            // Tránh truy vấn vượt quá trang cuối.
            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            var words = await query
                .OrderBy(x => x.Word)
                .ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // Thống kê tổng quan không phụ thuộc bộ lọc.
            ViewBag.TotalAll = await _context.BannedWords
                .CountAsync(cancellationToken);

            ViewBag.TotalActive = await _context.BannedWords
                .CountAsync(x => x.IsActive, cancellationToken);

            ViewBag.TotalInactive = await _context.BannedWords
                .CountAsync(x => !x.IsActive, cancellationToken);

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Total = total;
            ViewBag.TotalPages = totalPages;

            return View(words);
        }

        // =========================================================
        // THÊM TỪ NGỮ KIỂM DUYỆT
        // GET: /BannedWordsManagement/Create
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:BannedWords.Create")]
        public IActionResult Create()
        {
            return View(new BannedWord
            {
                IsActive = true
            });
        }

        // =========================================================
        // LƯU TỪ NGỮ KIỂM DUYỆT
        // POST: /BannedWordsManagement/Create
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:BannedWords.Create")]
        public async Task<IActionResult> Create(
            string? word,
            bool isActive = true,
            CancellationToken cancellationToken = default)
        {
            var normalizedWord = NormalizeText(word ?? string.Empty);

            var model = new BannedWord
            {
                Word = (word ?? string.Empty).Trim(),
                NormalizedWord = normalizedWord,
                IsActive = isActive
            };

            if (string.IsNullOrWhiteSpace(model.Word))
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    "Vui lòng nhập từ ngữ cần kiểm duyệt.");
            }
            else if (model.Word.Length > MaxWordLength)
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    $"Từ ngữ không được vượt quá {MaxWordLength} ký tự.");
            }

            if (string.IsNullOrWhiteSpace(normalizedWord))
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    "Từ ngữ không hợp lệ sau khi chuẩn hóa.");
            }
            else if (normalizedWord.Length > MaxWordLength)
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    $"Từ ngữ sau khi chuẩn hóa không được vượt quá {MaxWordLength} ký tự.");
            }

            if (ModelState.IsValid)
            {
                var duplicate = await _context.BannedWords
                    .AsNoTracking()
                    .AnyAsync(
                        x => x.NormalizedWord == normalizedWord,
                        cancellationToken);

                if (duplicate)
                {
                    ModelState.AddModelError(
                        nameof(model.Word),
                        "Từ ngữ này đã tồn tại trong danh sách kiểm duyệt.");
                }
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var adminId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            model.CreatedAt = DateTime.UtcNow;
            model.CreatedBy = adminId;

            try
            {
                _context.BannedWords.Add(model);

                await _context.SaveChangesAsync(cancellationToken);

                // Ghi nhật ký sau khi thêm thành công.
                await LogBannedWordActivityAsync(
                    "Create",
                    $"Đã thêm từ ngữ kiểm duyệt \"{model.Word}\".",
                    model,
                    newValues: new
                    {
                        model.Word,
                        model.NormalizedWord,
                        model.IsActive
                    },
                    cancellationToken: cancellationToken);

                _logger.LogInformation(
                    "Banned word {BannedWordId} created by {AdminId}.",
                    model.Id,
                    adminId);

                TempData["Success"] =
                    "Thêm từ ngữ kiểm duyệt thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Database error while creating a banned word.");

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu từ ngữ kiểm duyệt. Vui lòng kiểm tra dữ liệu và thử lại.");

                return View(model);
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
                    "Unexpected error while creating a banned word.");

                ModelState.AddModelError(
                    string.Empty,
                    "Đã xảy ra lỗi khi thêm từ ngữ kiểm duyệt.");

                return View(model);
            }
        }

        // =========================================================
        // CHỈNH SỬA TỪ NGỮ KIỂM DUYỆT
        // GET: /BannedWordsManagement/Edit/5
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:BannedWords.Edit")]
        public async Task<IActionResult> Edit(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            var model = await _context.BannedWords
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (model == null)
            {
                TempData["Error"] =
                    "Không tìm thấy từ ngữ kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }

            return View(model);
        }

        // =========================================================
        // LƯU CHỈNH SỬA TỪ NGỮ KIỂM DUYỆT
        // POST: /BannedWordsManagement/Edit/5
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:BannedWords.Edit")]
        public async Task<IActionResult> Edit(
            int id,
            string? word,
            bool isActive,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            var model = await _context.BannedWords
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (model == null)
            {
                TempData["Error"] =
                    "Không tìm thấy từ ngữ kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }

            var trimmedWord = (word ?? string.Empty).Trim();
            var normalizedWord = NormalizeText(trimmedWord);

            if (string.IsNullOrWhiteSpace(trimmedWord))
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    "Vui lòng nhập từ ngữ cần kiểm duyệt.");
            }
            else if (trimmedWord.Length > MaxWordLength)
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    $"Từ ngữ không được vượt quá {MaxWordLength} ký tự.");
            }

            if (string.IsNullOrWhiteSpace(normalizedWord))
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    "Từ ngữ không hợp lệ sau khi chuẩn hóa.");
            }
            else if (normalizedWord.Length > MaxWordLength)
            {
                ModelState.AddModelError(
                    nameof(model.Word),
                    $"Từ ngữ sau khi chuẩn hóa không được vượt quá {MaxWordLength} ký tự.");
            }

            if (ModelState.IsValid)
            {
                var duplicate = await _context.BannedWords
                    .AsNoTracking()
                    .AnyAsync(
                        x => x.Id != id &&
                             x.NormalizedWord == normalizedWord,
                        cancellationToken);

                if (duplicate)
                {
                    ModelState.AddModelError(
                        nameof(model.Word),
                        "Từ ngữ này đã tồn tại trong danh sách kiểm duyệt.");
                }
            }

            if (!ModelState.IsValid)
            {
                // Giữ nguyên các giá trị vừa nhập để hiển thị lại.
                model.Word = trimmedWord;
                model.IsActive = isActive;

                return View(model);
            }

            // Chụp dữ liệu cũ trước khi cập nhật.
            var oldValues = new
            {
                model.Word,
                model.NormalizedWord,
                model.IsActive
            };

            var adminId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            model.Word = trimmedWord;
            model.NormalizedWord = normalizedWord;
            model.IsActive = isActive;
            model.UpdatedAt = DateTime.UtcNow;
            model.UpdatedBy = adminId;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                // Ghi nhật ký sau khi cập nhật thành công.
                await LogBannedWordActivityAsync(
                    "Update",
                    $"Đã cập nhật từ ngữ kiểm duyệt \"{model.Word}\".",
                    model,
                    oldValues: oldValues,
                    newValues: new
                    {
                        model.Word,
                        model.NormalizedWord,
                        model.IsActive
                    },
                    cancellationToken: cancellationToken);

                _logger.LogInformation(
                    "Banned word {BannedWordId} updated by {AdminId}.",
                    model.Id,
                    adminId);

                TempData["Success"] =
                    "Cập nhật từ ngữ kiểm duyệt thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrency error while updating banned word {BannedWordId}.",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Dữ liệu vừa được thay đổi bởi người khác. Vui lòng tải lại trang.");

                return View(model);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Database error while updating banned word {BannedWordId}.",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu thay đổi. Vui lòng thử lại.");

                return View(model);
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
                    "Unexpected error while updating banned word {BannedWordId}.",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Đã xảy ra lỗi khi cập nhật từ ngữ kiểm duyệt.");

                return View(model);
            }
        }

        // =========================================================
        // BẬT / TẮT KIỂM DUYỆT
        // POST: /BannedWordsManagement/ToggleStatus/5
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:BannedWords.Edit")]
        public async Task<IActionResult> ToggleStatus(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            var model = await _context.BannedWords
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (model == null)
            {
                TempData["Error"] =
                    "Không tìm thấy từ ngữ kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }

            var adminId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            try
            {
                var oldIsActive = model.IsActive;

                model.IsActive = !model.IsActive;
                model.UpdatedAt = DateTime.UtcNow;
                model.UpdatedBy = adminId;

                await _context.SaveChangesAsync(cancellationToken);

                // Ghi nhật ký sau khi đổi trạng thái thành công.
                await LogBannedWordActivityAsync(
                    "ToggleStatus",
                    model.IsActive
                        ? $"Đã bật kiểm duyệt từ \"{model.Word}\"."
                        : $"Đã tắt kiểm duyệt từ \"{model.Word}\".",
                    model,
                    oldValues: new
                    {
                        IsActive = oldIsActive
                    },
                    newValues: new
                    {
                        model.IsActive
                    },
                    cancellationToken: cancellationToken);

                _logger.LogInformation(
                    "Banned word {BannedWordId} status changed to {IsActive} by {AdminId}.",
                    model.Id,
                    model.IsActive,
                    adminId);

                TempData["Success"] = model.IsActive
                    ? "Đã bật kiểm duyệt từ ngữ."
                    : "Đã tắt kiểm duyệt từ ngữ.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrency error while changing status of banned word {BannedWordId}.",
                    id);

                TempData["Error"] =
                    "Từ ngữ vừa được thay đổi bởi người khác. Vui lòng tải lại trang.";

                return RedirectToAction(nameof(Index));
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
                    "Error changing status of banned word {BannedWordId}.",
                    id);

                TempData["Error"] =
                    "Không thể thay đổi trạng thái kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }
        }

        // =========================================================
        // VÔ HIỆU HÓA TỪ NGỮ
        // POST: /BannedWordsManagement/Delete/5
        //
        // Không xóa vật lý khỏi database.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:BannedWords.Delete")]
        public async Task<IActionResult> Delete(
            int id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            var model = await _context.BannedWords
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (model == null)
            {
                TempData["Error"] =
                    "Không tìm thấy từ ngữ kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }

            if (!model.IsActive)
            {
                TempData["Error"] =
                    "Từ ngữ này đã được vô hiệu hóa trước đó.";

                return RedirectToAction(nameof(Index));
            }

            var adminId = User.FindFirst(
                ClaimTypes.NameIdentifier)?.Value;

            try
            {
                // Chụp dữ liệu cũ trước khi vô hiệu hóa.
                var oldValues = new
                {
                    model.Word,
                    model.NormalizedWord,
                    model.IsActive
                };

                // Vô hiệu hóa thay vì xóa vật lý.
                model.IsActive = false;
                model.UpdatedAt = DateTime.UtcNow;
                model.UpdatedBy = adminId;

                await _context.SaveChangesAsync(cancellationToken);

                // Ghi nhật ký sau khi vô hiệu hóa thành công.
                await LogBannedWordActivityAsync(
                    "Delete",
                    $"Đã vô hiệu hóa từ ngữ kiểm duyệt \"{model.Word}\".",
                    model,
                    oldValues: oldValues,
                    newValues: new
                    {
                        model.IsActive
                    },
                    cancellationToken: cancellationToken);

                _logger.LogInformation(
                    "Banned word {BannedWordId} deactivated by {AdminId}.",
                    model.Id,
                    adminId);

                TempData["Success"] =
                    "Đã vô hiệu hóa từ ngữ kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Concurrency error while deactivating banned word {BannedWordId}.",
                    id);

                TempData["Error"] =
                    "Từ ngữ vừa được thay đổi bởi người khác. Vui lòng tải lại trang.";

                return RedirectToAction(nameof(Index));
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
                    "Error deactivating banned word {BannedWordId}.",
                    id);

                TempData["Error"] =
                    "Không thể vô hiệu hóa từ ngữ kiểm duyệt.";

                return RedirectToAction(nameof(Index));
            }
        }

        // =========================================================
        // CHUẨN HÓA TỪ NGỮ
        //
        // Ví dụ:
        // "ĐỒ NGỐC" -> "do ngoc"
        // "đồ-ngốc" -> "do ngoc"
        //
        // Phải thống nhất với ContentModerationService.
        // =========================================================

        private static string NormalizeText(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            var text = input
                .Normalize(NormalizationForm.FormD)
                .ToLowerInvariant()
                .Replace('đ', 'd');

            var builder = new StringBuilder(text.Length);

            foreach (var character in text)
            {
                var category =
                    CharUnicodeInfo.GetUnicodeCategory(character);

                if (category == UnicodeCategory.NonSpacingMark ||
                    category == UnicodeCategory.SpacingCombiningMark ||
                    category == UnicodeCategory.EnclosingMark)
                {
                    continue;
                }

                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                }
                else
                {
                    builder.Append(' ');
                }
            }

            return Regex.Replace(
                    builder.ToString(),
                    @"\s+",
                    " ")
                .Trim();
        }
    }
}
