
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class SystemErrorLogsController : AdminBaseController
    {
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;
        private const int MaxKeywordLength = 200;
        private const int MaxResolutionNoteLength = 2000;
        private const int VietnamUtcOffsetHours = 7;

        private static readonly string[] AllowedLevels =
        {
            "Warning",
            "Error",
            "Critical"
        };

        private static readonly string[] AllowedStatuses =
        {
            "Resolved",
            "Unresolved"
        };

        private readonly AppDbContext _context;
        private readonly ILogger<SystemErrorLogsController> _logger;

        public SystemErrorLogsController(
            AppDbContext context,
            ILogger<SystemErrorLogsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: /SystemErrorLogs
        [HttpGet]
        public async Task<IActionResult> Index(
            string? keyword,
            string? level,
            string? status,
            DateTime? fromDate,
            DateTime? toDate,
            int page = 1,
            int pageSize = DefaultPageSize,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            pageSize = pageSize <= 0
                ? DefaultPageSize
                : Math.Clamp(pageSize, 1, MaxPageSize);

            // Chuẩn hóa dữ liệu đầu vào.
            keyword = string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();

            if (keyword?.Length > MaxKeywordLength)
            {
                keyword = keyword[..MaxKeywordLength];

                ModelState.AddModelError(
                    nameof(keyword),
                    $"Từ khóa không được vượt quá {MaxKeywordLength} ký tự.");
            }

            level = string.IsNullOrWhiteSpace(level)
                ? null
                : level.Trim();

            status = string.IsNullOrWhiteSpace(status)
                ? null
                : status.Trim();

            // Chỉ chấp nhận các mức độ lỗi hợp lệ.
            if (level != null &&
                !AllowedLevels.Contains(
                    level,
                    StringComparer.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    nameof(level),
                    "Mức độ lỗi không hợp lệ.");

                level = null;
            }

            // Chỉ chấp nhận các trạng thái hợp lệ.
            if (status != null &&
                !AllowedStatuses.Contains(
                    status,
                    StringComparer.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    nameof(status),
                    "Trạng thái xử lý không hợp lệ.");

                status = null;
            }

            if (level != null)
            {
                level = AllowedLevels.First(
                    x => x.Equals(
                        level,
                        StringComparison.OrdinalIgnoreCase));
            }

            if (status != null)
            {
                status = AllowedStatuses.First(
                    x => x.Equals(
                        status,
                        StringComparison.OrdinalIgnoreCase));
            }

            // Kiểm tra khoảng ngày.
            if (fromDate.HasValue &&
                toDate.HasValue &&
                fromDate.Value.Date > toDate.Value.Date)
            {
                ModelState.AddModelError(
                    nameof(toDate),
                    "Ngày bắt đầu không được lớn hơn ngày kết thúc.");
            }

            IQueryable<SystemErrorLog> query =
                _context.SystemErrorLogs.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.Message.Contains(keyword) ||
                    (x.Source != null &&
                     x.Source.Contains(keyword)) ||
                    (x.RequestPath != null &&
                     x.RequestPath.Contains(keyword)) ||
                    (x.UserName != null &&
                     x.UserName.Contains(keyword)));
            }

            if (level != null)
            {
                query = query.Where(x => x.Level == level);
            }

            if (status == "Resolved")
            {
                query = query.Where(x => x.IsResolved);
            }
            else if (status == "Unresolved")
            {
                query = query.Where(x => !x.IsResolved);
            }

            // Ngày lọc được hiểu theo giờ Việt Nam (UTC+7).
            if (fromDate.HasValue)
            {
                var fromUtc = DateTime.SpecifyKind(
                    fromDate.Value.Date.AddHours(-VietnamUtcOffsetHours),
                    DateTimeKind.Utc);

                query = query.Where(x => x.OccurredAt >= fromUtc);
            }

            if (toDate.HasValue)
            {
                var toUtc = DateTime.SpecifyKind(
                    toDate.Value.Date.AddDays(1)
                        .AddHours(-VietnamUtcOffsetHours),
                    DateTimeKind.Utc);

                query = query.Where(x => x.OccurredAt < toUtc);
            }

            // Không thực hiện truy vấn với khoảng ngày không hợp lệ.
            if (fromDate.HasValue &&
                toDate.HasValue &&
                fromDate.Value.Date > toDate.Value.Date)
            {
                query = query.Where(x => false);
            }

            var totalRecords = await query.CountAsync(
                cancellationToken);

            var totalPages = (int)Math.Ceiling(
                totalRecords / (double)pageSize);

            page = totalPages > 0
                ? Math.Min(page, totalPages)
                : 1;

            var items = await query
                .OrderByDescending(x => x.OccurredAt)
                .ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // Giữ lại bộ lọc khi chuyển trang.
            ViewBag.Keyword = keyword;
            ViewBag.Level = level;
            ViewBag.Status = status;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalRecords = totalRecords;
            ViewBag.TotalPages = totalPages;

            return View(items);
        }

        // GET: /SystemErrorLogs/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(
            long id,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
                return NotFound();

            var log = await _context.SystemErrorLogs
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (log == null)
                return NotFound();

            return View(log);
        }

        // POST: /SystemErrorLogs/Resolve/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(
            long id,
            string? resolutionNote,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0)
                return NotFound();

            var log = await _context.SystemErrorLogs
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (log == null)
                return NotFound();

            if (log.IsResolved)
            {
                TempData["Info"] =
                    "Lỗi này đã được đánh dấu xử lý trước đó.";

                return RedirectToAction(
                    nameof(Details),
                    new { id });
            }

            // Chuẩn hóa và giới hạn ghi chú xử lý.
            resolutionNote = string.IsNullOrWhiteSpace(resolutionNote)
                ? null
                : resolutionNote.Trim();

            if (resolutionNote?.Length > MaxResolutionNoteLength)
            {
                resolutionNote = resolutionNote[..MaxResolutionNoteLength];
            }

            log.IsResolved = true;
            log.ResolvedAt = DateTime.UtcNow;

            log.ResolvedBy = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            log.ResolutionNote = resolutionNote;

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                TempData["Success"] =
                    "Đã cập nhật trạng thái xử lý lỗi.";
            }
            catch (OperationCanceledException)
            {
                // Không nuốt lỗi khi request bị hủy.
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể cập nhật trạng thái SystemErrorLog ID {Id}",
                    id);

                TempData["Error"] =
                    "Không thể cập nhật trạng thái xử lý. Vui lòng thử lại.";
            }

            return RedirectToAction(
                nameof(Details),
                new { id });
        }
    }
}
