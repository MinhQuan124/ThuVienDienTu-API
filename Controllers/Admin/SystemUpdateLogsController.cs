using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClosedXML.Excel;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class SystemUpdateLogsController : AdminBaseController
    {
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;
        private const int VietnamUtcOffsetHours = 7;

        private static readonly string[] AllowedCategories =
        {
            "Backend",
            "Frontend",
            "Database",
            "UI/UX",
            "Security",
            "Configuration",
            "Other"
        };

        private static readonly string[] AllowedStatuses =
        {
            "Success",
            "Failed",
            "Partial"
        };

        private readonly AppDbContext _context;
        private readonly ILogger<SystemUpdateLogsController> _logger;

        public SystemUpdateLogsController(
            AppDbContext context,
            ILogger<SystemUpdateLogsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // GET: /SystemUpdateLogs
        [HttpGet]
        public async Task<IActionResult> Index(
            string? keyword,
            string? category,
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

            keyword = keyword?.Trim();
            category = category?.Trim();
            status = status?.Trim();

            IQueryable<SystemUpdateLog> query = _context.SystemUpdateLogs
                .AsNoTracking();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                query = query.Where(x =>
                    x.Version.Contains(keyword) ||
                    x.Title.Contains(keyword) ||
                    x.Description.Contains(keyword) ||
                    (x.ChangedItems != null &&
                     x.ChangedItems.Contains(keyword)) ||
                    (x.DeployedByName != null &&
                     x.DeployedByName.Contains(keyword)) ||
                    (x.Notes != null &&
                     x.Notes.Contains(keyword)));
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(x => x.Category == category);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(x => x.Status == status);
            }

            // Ngày lọc được hiểu theo giờ Việt Nam (UTC+7).
            if (fromDate.HasValue)
            {
                var fromUtc = DateTime.SpecifyKind(
                    fromDate.Value.Date.AddHours(-VietnamUtcOffsetHours),
                    DateTimeKind.Utc);

                query = query.Where(x => x.DeployedAt >= fromUtc);
            }

            if (toDate.HasValue)
            {
                var toUtc = DateTime.SpecifyKind(
                    toDate.Value.Date.AddDays(1)
                        .AddHours(-VietnamUtcOffsetHours),
                    DateTimeKind.Utc);

                query = query.Where(x => x.DeployedAt < toUtc);
            }

            if (fromDate.HasValue && toDate.HasValue &&
                fromDate.Value.Date > toDate.Value.Date)
            {
                ModelState.AddModelError(
                    nameof(toDate),
                    "Ngày bắt đầu không được lớn hơn ngày kết thúc.");

                query = query.Where(x => false);
            }

            var totalRecords = await query.CountAsync(cancellationToken);

            var totalPages = (int)Math.Ceiling(
                totalRecords / (double)pageSize);

            page = totalPages > 0
                ? Math.Min(page, totalPages)
                : 1;

            var items = await query
                .OrderByDescending(x => x.DeployedAt)
                .ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            ViewBag.Keyword = keyword;
            ViewBag.Category = category;
            ViewBag.Status = status;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalRecords = totalRecords;
            ViewBag.TotalPages = totalPages;

            ViewBag.Categories = AllowedCategories;
            ViewBag.Statuses = AllowedStatuses;

            return View(items);
        }

        // GET: /SystemUpdateLogs/Create
        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Categories = AllowedCategories;
            ViewBag.Statuses = AllowedStatuses;

            // Giá trị mặc định cho input datetime-local theo giờ Việt Nam.
            ViewBag.DeployedAtLocal = DateTime.UtcNow
                .AddHours(VietnamUtcOffsetHours)
                .ToString("yyyy-MM-ddTHH:mm");

            return View();
        }

        // POST: /SystemUpdateLogs/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            string? version,
            string? title,
            string? category,
            string? description,
            string? changedItems,
            DateTime? deployedAtLocal,
            string? status,
            string? notes,
            CancellationToken cancellationToken = default)
        {
            version = version?.Trim();
            title = title?.Trim();
            category = category?.Trim();
            description = description?.Trim();

            changedItems = string.IsNullOrWhiteSpace(changedItems)
                ? null
                : changedItems.Trim();

            status = status?.Trim();

            notes = string.IsNullOrWhiteSpace(notes)
                ? null
                : notes.Trim();

            // Kiểm tra dữ liệu đầu vào.
            if (string.IsNullOrWhiteSpace(version))
            {
                ModelState.AddModelError(
                    nameof(version),
                    "Vui lòng nhập phiên bản cập nhật.");
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                ModelState.AddModelError(
                    nameof(title),
                    "Vui lòng nhập tiêu đề cập nhật.");
            }

            if (string.IsNullOrWhiteSpace(category) ||
                !AllowedCategories.Contains(category))
            {
                ModelState.AddModelError(
                    nameof(category),
                    "Nhóm cập nhật không hợp lệ.");
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                ModelState.AddModelError(
                    nameof(description),
                    "Vui lòng nhập nội dung cập nhật.");
            }

            if (!deployedAtLocal.HasValue)
            {
                ModelState.AddModelError(
                    nameof(deployedAtLocal),
                    "Vui lòng chọn thời gian triển khai.");
            }

            if (string.IsNullOrWhiteSpace(status) ||
                !AllowedStatuses.Contains(status))
            {
                ModelState.AddModelError(
                    nameof(status),
                    "Trạng thái triển khai không hợp lệ.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Categories = AllowedCategories;
                ViewBag.Statuses = AllowedStatuses;

                ViewBag.DeployedAtLocal = deployedAtLocal?
                    .ToString("yyyy-MM-ddTHH:mm");

                return View();
            }

            // datetime-local được hiểu là giờ Việt Nam (UTC+7).
            var deployedAtUtc = DateTime.SpecifyKind(
                deployedAtLocal!.Value.AddHours(-VietnamUtcOffsetHours),
                DateTimeKind.Utc);

            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            var userName =
                User.FindFirstValue(ClaimTypes.Name) ??
                User.Identity?.Name;

            var log = new SystemUpdateLog
            {
                Version = version!,
                Title = title!,
                Category = category!,
                Description = description!,
                ChangedItems = changedItems,
                DeployedAt = deployedAtUtc,
                DeployedBy = userId,

                DeployedByName = string.IsNullOrWhiteSpace(userName)
                    ? "Không xác định"
                    : userName.Trim().Length > 150
                        ? userName.Trim()[..150]
                        : userName.Trim(),

                Status = status!,
                Notes = notes,
                CreatedAt = DateTime.UtcNow
            };

            _context.SystemUpdateLogs.Add(log);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);

                TempData["Success"] =
                    "Đã ghi nhận nhật ký cập nhật hệ thống.";

                return RedirectToAction(
                    nameof(Details),
                    new { id = log.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể tạo SystemUpdateLog. Version: {Version}, Title: {Title}",
                    version,
                    title);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu nhật ký cập nhật. Vui lòng kiểm tra lại dữ liệu hoặc thử lại.");

                ViewBag.Categories = AllowedCategories;
                ViewBag.Statuses = AllowedStatuses;

                ViewBag.DeployedAtLocal = deployedAtLocal?
                    .ToString("yyyy-MM-ddTHH:mm");

                return View();
            }
        }

        // ============================================================
        // EXPORT EXCEL
        // GET: /SystemUpdateLogs/ExportExcel
        // Xuất toàn bộ dữ liệu phù hợp bộ lọc, không giới hạn phân trang.
        // ============================================================

        [HttpGet]
        public async Task<IActionResult> ExportExcel(
            string? keyword,
            string? category,
            string? status,
            DateTime? fromDate,
            DateTime? toDate,
            CancellationToken cancellationToken = default)
        {
            try
            {
                keyword = keyword?.Trim();
                category = category?.Trim();
                status = status?.Trim();

                IQueryable<SystemUpdateLog> query =
                    _context.SystemUpdateLogs.AsNoTracking();

                // Lọc từ khóa.
                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    query = query.Where(x =>
                        x.Version.Contains(keyword) ||
                        x.Title.Contains(keyword) ||
                        x.Description.Contains(keyword) ||
                        (x.ChangedItems != null &&
                         x.ChangedItems.Contains(keyword)) ||
                        (x.DeployedByName != null &&
                         x.DeployedByName.Contains(keyword)) ||
                        (x.Notes != null &&
                         x.Notes.Contains(keyword)));
                }

                // Lọc nhóm cập nhật.
                if (!string.IsNullOrWhiteSpace(category) &&
                    AllowedCategories.Contains(category))
                {
                    query = query.Where(x => x.Category == category);
                }

                // Lọc trạng thái.
                if (!string.IsNullOrWhiteSpace(status) &&
                    AllowedStatuses.Contains(status))
                {
                    query = query.Where(x => x.Status == status);
                }

                // Lọc từ ngày theo giờ Việt Nam.
                if (fromDate.HasValue)
                {
                    var fromUtc = DateTime.SpecifyKind(
                        fromDate.Value.Date.AddHours(-VietnamUtcOffsetHours),
                        DateTimeKind.Utc);

                    query = query.Where(x => x.DeployedAt >= fromUtc);
                }

                // Lọc đến ngày theo giờ Việt Nam.
                // Dùng mốc đầu ngày kế tiếp để không bỏ sót dữ liệu.
                if (toDate.HasValue)
                {
                    var toUtc = DateTime.SpecifyKind(
                        toDate.Value.Date
                            .AddDays(1)
                            .AddHours(-VietnamUtcOffsetHours),
                        DateTimeKind.Utc);

                    query = query.Where(x => x.DeployedAt < toUtc);
                }

                if (fromDate.HasValue &&
                    toDate.HasValue &&
                    fromDate.Value.Date > toDate.Value.Date)
                {
                    return BadRequest(
                        "Ngày bắt đầu không được lớn hơn ngày kết thúc.");
                }

                // Lấy toàn bộ dữ liệu phù hợp bộ lọc.
                var logs = await query
                    .OrderByDescending(x => x.DeployedAt)
                    .ThenByDescending(x => x.Id)
                    .ToListAsync(cancellationToken);

                using var workbook = new XLWorkbook();

                var ws = workbook.Worksheets.Add("Nhat ky cap nhat");

                const int titleRow = 1;
                const int subtitleRow = 2;
                const int infoRow = 4;
                const int headerRow = 6;
                const int firstDataRow = 7;

                // ----------------------------------------------------
                // TIÊU ĐỀ BÁO CÁO
                // ----------------------------------------------------

                ws.Cell(titleRow, 1).Value =
                    "THƯ VIỆN ĐIỆN TỬ TỈNH PHÚ THỌ";

                ws.Range(titleRow, 1, titleRow, 9).Merge();

                ws.Cell(titleRow, 1).Style.Font.Bold = true;
                ws.Cell(titleRow, 1).Style.Font.FontSize = 14;
                ws.Cell(titleRow, 1).Style.Font.FontColor =
                    XLColor.FromHtml("#17365D");

                ws.Cell(titleRow, 1).Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                ws.Cell(subtitleRow, 1).Value =
                    "BÁO CÁO NHẬT KÝ CẬP NHẬT HỆ THỐNG";

                ws.Range(subtitleRow, 1, subtitleRow, 9).Merge();

                ws.Cell(subtitleRow, 1).Style.Font.Bold = true;
                ws.Cell(subtitleRow, 1).Style.Font.FontSize = 16;
                ws.Cell(subtitleRow, 1).Style.Font.FontColor =
                    XLColor.FromHtml("#1D4ED8");

                ws.Cell(subtitleRow, 1).Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                // ----------------------------------------------------
                // THÔNG TIN XUẤT BÁO CÁO
                // ----------------------------------------------------

                ws.Cell(infoRow, 1).Value = "Thời điểm xuất:";

                ws.Cell(infoRow, 2).Value =
                    DateTime.UtcNow.AddHours(VietnamUtcOffsetHours);

                ws.Cell(infoRow, 2).Style.DateFormat.Format =
                    "dd/MM/yyyy HH:mm:ss";

                ws.Cell(infoRow, 4).Value = "Tổng số bản ghi:";
                ws.Cell(infoRow, 5).Value = logs.Count;

                ws.Cell(infoRow, 7).Value = "Bộ lọc:";

                ws.Cell(infoRow, 8).Value = string.Join(
                    " | ",
                    new[]
                    {
                        string.IsNullOrWhiteSpace(keyword)
                            ? null
                            : $"Từ khóa: {keyword}",

                        string.IsNullOrWhiteSpace(category)
                            ? null
                            : $"Nhóm: {category}",

                        string.IsNullOrWhiteSpace(status)
                            ? null
                            : $"Trạng thái: {status}",

                        fromDate.HasValue
                            ? $"Từ ngày: {fromDate.Value:dd/MM/yyyy}"
                            : null,

                        toDate.HasValue
                            ? $"Đến ngày: {toDate.Value:dd/MM/yyyy}"
                            : null
                    }.Where(x => x != null));

                ws.Range(infoRow, 1, infoRow, 9)
                    .Style.Font.FontSize = 10;

                ws.Range(infoRow, 1, infoRow, 9)
                    .Style.Font.FontColor = XLColor.FromHtml("#475569");

                // ----------------------------------------------------
                // TIÊU ĐỀ CỘT
                // ----------------------------------------------------

                var headers = new[]
                {
                    "STT",
                    "Mã nhật ký",
                    "Phiên bản",
                    "Tiêu đề cập nhật",
                    "Nhóm cập nhật",
                    "Nội dung cập nhật",
                    "Các hạng mục thay đổi",
                    "Người triển khai",
                    "Thời gian triển khai (VN)",
                    "Trạng thái",
                    "Ghi chú",
                    "Mã người triển khai",
                    "Thời điểm tạo (UTC)"
                };

                for (var i = 0; i < headers.Length; i++)
                {
                    ws.Cell(headerRow, i + 1).Value = headers[i];
                }

                var headerRange =
                    ws.Range(headerRow, 1, headerRow, headers.Length);

                headerRange.Style.Font.Bold = true;
                headerRange.Style.Font.FontColor = XLColor.White;

                headerRange.Style.Fill.BackgroundColor =
                    XLColor.FromHtml("#1E3A5F");

                headerRange.Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                headerRange.Style.Alignment.Vertical =
                    XLAlignmentVerticalValues.Center;

                headerRange.Style.Alignment.WrapText = true;

                headerRange.Style.Border.BottomBorder =
                    XLBorderStyleValues.Medium;

                headerRange.Style.Border.BottomBorderColor =
                    XLColor.FromHtml("#0F172A");

                ws.Row(headerRow).Height = 32;

                // ----------------------------------------------------
                // DỮ LIỆU
                // ----------------------------------------------------

                for (var i = 0; i < logs.Count; i++)
                {
                    var log = logs[i];

                    var row = firstDataRow + i;

                    var deployedAtVietnam =
                        DateTime.SpecifyKind(
                            log.DeployedAt,
                            DateTimeKind.Utc)
                        .AddHours(VietnamUtcOffsetHours);

                    ws.Cell(row, 1).Value = i + 1;
                    ws.Cell(row, 2).Value = log.Id;
                    ws.Cell(row, 3).Value = log.Version;
                    ws.Cell(row, 4).Value = log.Title;

                    ws.Cell(row, 5).Value =
                        GetExportCategoryName(log.Category);

                    ws.Cell(row, 6).Value = log.Description;
                    ws.Cell(row, 7).Value = log.ChangedItems;
                    ws.Cell(row, 8).Value = log.DeployedByName;

                    ws.Cell(row, 9).Value = deployedAtVietnam;

                    ws.Cell(row, 9).Style.DateFormat.Format =
                        "dd/MM/yyyy HH:mm:ss";

                    ws.Cell(row, 10).Value =
                        GetExportStatusName(log.Status);

                    ws.Cell(row, 11).Value = log.Notes;
                    ws.Cell(row, 12).Value = log.DeployedBy;

                    ws.Cell(row, 13).Value =
                        DateTime.SpecifyKind(
                            log.CreatedAt,
                            DateTimeKind.Utc);

                    ws.Cell(row, 13).Style.DateFormat.Format =
                        "dd/MM/yyyy HH:mm:ss";

                    var rowRange =
                        ws.Range(row, 1, row, headers.Length);

                    rowRange.Style.Alignment.Vertical =
                        XLAlignmentVerticalValues.Top;

                    rowRange.Style.Alignment.WrapText = true;

                    rowRange.Style.Border.BottomBorder =
                        XLBorderStyleValues.Hair;

                    rowRange.Style.Border.BottomBorderColor =
                        XLColor.FromHtml("#E2E8F0");

                    // Dòng xen kẽ màu nền.
                    if (i % 2 == 1)
                    {
                        rowRange.Style.Fill.BackgroundColor =
                            XLColor.FromHtml("#F8FAFC");
                    }

                    // Định dạng màu theo trạng thái.
                    var statusCell = ws.Cell(row, 10);

                    statusCell.Style.Font.Bold = true;

                    if (log.Status == "Success")
                    {
                        statusCell.Style.Font.FontColor =
                            XLColor.FromHtml("#047857");

                        statusCell.Style.Fill.BackgroundColor =
                            XLColor.FromHtml("#ECFDF5");
                    }
                    else if (log.Status == "Failed")
                    {
                        statusCell.Style.Font.FontColor =
                            XLColor.FromHtml("#B91C1C");

                        statusCell.Style.Fill.BackgroundColor =
                            XLColor.FromHtml("#FEF2F2");
                    }
                    else
                    {
                        statusCell.Style.Font.FontColor =
                            XLColor.FromHtml("#B45309");

                        statusCell.Style.Fill.BackgroundColor =
                            XLColor.FromHtml("#FFFBEB");
                    }
                }

                // ----------------------------------------------------
                // ĐỊNH DẠNG BẢNG
                // ----------------------------------------------------

                var lastDataRow = logs.Count == 0
                    ? headerRow
                    : firstDataRow + logs.Count - 1;

                ws.Range(
                    headerRow,
                    1,
                    lastDataRow,
                    headers.Length).SetAutoFilter();

                ws.SheetView.FreezeRows(headerRow);

                // Độ rộng cột.
                ws.Column(1).Width = 8;
                ws.Column(2).Width = 13;
                ws.Column(3).Width = 16;
                ws.Column(4).Width = 30;
                ws.Column(5).Width = 23;
                ws.Column(6).Width = 48;
                ws.Column(7).Width = 42;
                ws.Column(8).Width = 24;
                ws.Column(9).Width = 22;
                ws.Column(10).Width = 16;
                ws.Column(11).Width = 38;
                ws.Column(12).Width = 30;
                ws.Column(13).Width = 22;

                if (logs.Count > 0)
                {
                    ws.Range(
                        firstDataRow,
                        1,
                        lastDataRow,
                        headers.Length)
                        .Style.Alignment.Vertical =
                        XLAlignmentVerticalValues.Top;

                    ws.Rows(firstDataRow, lastDataRow)
                        .AdjustToContents(28, 90);
                }

                // ----------------------------------------------------
                // THIẾT LẬP IN ẤN
                // ----------------------------------------------------

                ws.PageSetup.PageOrientation =
                    XLPageOrientation.Landscape;

                ws.PageSetup.PaperSize = XLPaperSize.A4Paper;

                ws.PageSetup.FitToPages(1, 0);

                ws.PageSetup.PagesWide = 1;

                ws.PageSetup.CenterHorizontally = true;

                ws.PageSetup.Margins.Top = 0.5;
                ws.PageSetup.Margins.Bottom = 0.5;
                ws.PageSetup.Margins.Left = 0.25;
                ws.PageSetup.Margins.Right = 0.25;

                ws.PageSetup.SetRowsToRepeatAtTop(
                    headerRow,
                    headerRow);

                ws.Column(6).Style.Alignment.WrapText = true;
                ws.Column(7).Style.Alignment.WrapText = true;
                ws.Column(11).Style.Alignment.WrapText = true;

                // ----------------------------------------------------
                // TRẢ FILE EXCEL
                // ----------------------------------------------------

                using var stream = new MemoryStream();

                workbook.SaveAs(stream);

                var fileName =
                    $"Nhat_ky_cap_nhat_he_thong_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

                return File(
                    stream.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xuất Excel nhật ký cập nhật hệ thống.");

                return Problem(
                    title: "Không thể xuất Excel",
                    detail: "Đã xảy ra lỗi khi tạo báo cáo. Vui lòng thử lại.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        // ------------------------------------------------------------
        // HỖ TRỢ VIỆT HÓA NHÓM CẬP NHẬT
        // ------------------------------------------------------------

        private static string GetExportCategoryName(string? category) =>
            category switch
            {
                "Backend" => "Máy chủ (Backend)",
                "Frontend" => "Giao diện người dùng",
                "Database" => "Cơ sở dữ liệu",
                "UI/UX" => "Giao diện và trải nghiệm",
                "Security" => "Bảo mật",
                "Configuration" => "Cấu hình",
                "Other" => "Khác",

                _ => string.IsNullOrWhiteSpace(category)
                    ? "Khác"
                    : category
            };

        // ------------------------------------------------------------
        // HỖ TRỢ VIỆT HÓA TRẠNG THÁI
        // ------------------------------------------------------------

        private static string GetExportStatusName(string? status) =>
            status switch
            {
                "Success" => "Thành công",
                "Failed" => "Thất bại",
                "Partial" => "Một phần",

                _ => string.IsNullOrWhiteSpace(status)
                    ? "Không xác định"
                    : status
            };

        // GET: /SystemUpdateLogs/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(
            long id,
            CancellationToken cancellationToken = default)
        {
            var log = await _context.SystemUpdateLogs
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (log == null)
            {
                return NotFound();
            }

            return View(log);
        }
    }
}