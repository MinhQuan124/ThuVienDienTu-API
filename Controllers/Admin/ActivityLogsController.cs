
using Microsoft.AspNetCore.Mvc;
using ClosedXML.Excel;
using System.Text.Encodings.Web;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.ViewModels.Audit;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Quản lý và tra cứu nhật ký hoạt động toàn hệ thống.
    /// Chỉ Admin được phép truy cập thông qua AdminBaseController.
    /// </summary>
    public class ActivityLogsController : AdminBaseController
    {
        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;

        // Việt Nam sử dụng UTC+7, không áp dụng giờ mùa hè.
        private const int VietnamUtcOffsetHours = 7;

        private readonly AppDbContext _context;
        private readonly ILogger<ActivityLogsController> _logger;

        // Danh mục phân hệ chuẩn.
        private static readonly string[] StandardModules =
        {
            "Authentication",
            "Books",
            "Readers",
            "Users",
            "Staff",
            "Authors",
            "Categories",
            "Publishers",
            "News",
            "Forum",
            "Comments",
            "Reports",
            "Permissions",
            "Settings",
            "System"
        };

        // Danh mục hành động chuẩn.
        private static readonly string[] StandardActions =
        {
            "Login",
            "Logout",
            "LoginFailed",
            "LoginLocked",
            "Create",
            "Update",
            "Delete",
            "View",
            "Read",
            "Search",
            "Favorite",
            "Comment",
            "Report",
            "ChangePassword",
            "ChangeRole",
            "Export"
        };

        public ActivityLogsController(
            AppDbContext context,
            ILogger<ActivityLogsController> logger)
        {
            _context = context;
            _logger = logger;
        }

        // =========================================================
        // CHUYỂN ĐỔI NGÀY GIỜ VIỆT NAM SANG UTC
        // =========================================================

        /// <summary>
        /// Chuyển thời điểm đầu ngày Việt Nam sang UTC.
        /// Ví dụ: 23/11/2026 00:00 giờ Việt Nam
        ///        = 22/11/2026 17:00 UTC.
        /// </summary>
        private static DateTime VietnamDateToUtc(DateTime date)
        {
            var vietnamDate = new DateTime(
                date.Year,
                date.Month,
                date.Day,
                0,
                0,
                0,
                DateTimeKind.Utc);

            return vietnamDate.AddHours(-VietnamUtcOffsetHours);
        }

        // =========================================================
        // LẤY DANH SÁCH MODULE VÀ ACTION
        // =========================================================

        private async Task<(List<string> Modules, List<string> Actions)>
            GetFilterOptionsAsync(CancellationToken cancellationToken)
        {
            var existingModules = await _context.ActivityLogs
                .AsNoTracking()
                .Where(x => x.Module != null && x.Module != "")
                .Select(x => x.Module)
                .Distinct()
                .ToListAsync(cancellationToken);

            var existingActions = await _context.ActivityLogs
                .AsNoTracking()
                .Where(x => x.Action != null && x.Action != "")
                .Select(x => x.Action)
                .Distinct()
                .ToListAsync(cancellationToken);

            var modules = StandardModules
                .Concat(existingModules)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            var actions = StandardActions
                .Concat(existingActions)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();

            return (modules, actions);
        }

        // =========================================================
        // BỔ SUNG TÊN NGƯỜI THỰC HIỆN TỪ BẢNG USERS
        // =========================================================

        /// <summary>
        /// Dữ liệu người dùng hiện tại được dùng để hiển thị.
        /// Không cập nhật ngược vào bảng ActivityLogs.
        /// </summary>
        private async Task PopulateActorDisplayAsync(
            IEnumerable<ActivityLog> logs,
            CancellationToken cancellationToken)
        {
            var logList = logs
                .Where(x => !string.IsNullOrWhiteSpace(x.UserId))
                .ToList();

            if (logList.Count == 0)
                return;

            var userIds = logList
                .Select(x => x.UserId!)
                .Distinct()
                .ToList();

            var users = await _context.Users
                .AsNoTracking()
                .Where(x => userIds.Contains(x.Id))
                .Select(x => new
                {
                    x.Id,
                    x.FullName,
                    x.PhoneNumber,
                    x.Email
                })
                .ToListAsync(cancellationToken);

            var userLookup = users.ToDictionary(
                x => x.Id,
                x => x);

            foreach (var log in logList)
            {
                if (!userLookup.TryGetValue(log.UserId!, out var user))
                    continue;

                // Ưu tiên tên hiện tại trong hồ sơ tài khoản.
                if (!string.IsNullOrWhiteSpace(user.FullName))
                    log.FullName = user.FullName;

                // Model User hiện không có UserName riêng.
                // Số điện thoại là thông tin phụ dễ nhận diện nhất,
                // email được dùng làm phương án dự phòng.
                var accountIdentifier =
                    !string.IsNullOrWhiteSpace(user.PhoneNumber)
                        ? user.PhoneNumber
                        : user.Email;

                if (!string.IsNullOrWhiteSpace(accountIdentifier))
                    log.UserName = accountIdentifier;
            }
        }

        // =========================================================
        // DANH SÁCH NHẬT KÝ
        // GET: /ActivityLogs
        // GET: /ActivityLogs?UserType=Staff
        // GET: /ActivityLogs?UserType=Reader
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Index(
            [FromQuery] ActivityLogFilterViewModel filter,
            CancellationToken cancellationToken)
        {
            try
            {
                filter ??= new ActivityLogFilterViewModel();

                // -------------------------------------------------
                // CHUẨN HÓA PHÂN TRANG
                // -------------------------------------------------

                filter.Page = Math.Max(1, filter.Page);

                filter.PageSize = filter.PageSize <= 0
                    ? DefaultPageSize
                    : Math.Clamp(filter.PageSize, 1, MaxPageSize);

                // -------------------------------------------------
                // CHUẨN HÓA ĐẦU VÀO
                // -------------------------------------------------

                filter.Keyword = filter.Keyword?.Trim();
                filter.UserType = filter.UserType?.Trim();
                filter.UserRole = filter.UserRole?.Trim();
                filter.Module = filter.Module?.Trim();
                filter.Action = filter.Action?.Trim();

                // -------------------------------------------------
                // LẤY DANH SÁCH LỰA CHỌN
                // -------------------------------------------------

                var filterOptions = await GetFilterOptionsAsync(
                    cancellationToken);

                // -------------------------------------------------
                // KIỂM TRA KHOẢNG NGÀY
                // Ngày trên giao diện được hiểu là giờ Việt Nam.
                // -------------------------------------------------

                if (filter.FromDate.HasValue &&
                    filter.ToDate.HasValue &&
                    filter.FromDate.Value.Date > filter.ToDate.Value.Date)
                {
                    ModelState.AddModelError(
                        nameof(filter.ToDate),
                        "Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");

                    return View(new ActivityLogsIndexViewModel
                    {
                        Filter = filter,
                        Items = new List<ActivityLog>(),

                        ModuleOptions = filterOptions.Modules,
                        ActionOptions = filterOptions.Actions,

                        PageSize = filter.PageSize,
                        CurrentPage = 1,
                        TotalRecords = 0,
                        TotalPages = 0
                    });
                }

                // -------------------------------------------------
                // KHỞI TẠO TRUY VẤN
                // -------------------------------------------------

                IQueryable<ActivityLog> query =
                    _context.ActivityLogs.AsNoTracking();

                // -------------------------------------------------
                // TÌM KIẾM TỔNG QUÁT
                // -------------------------------------------------

                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    var keyword = filter.Keyword;

                    // Tìm cả tên, số điện thoại và email trong hồ sơ Users,
                    // giúp tìm được nhật ký cũ chỉ lưu UserId.
                    var matchingUserIds = _context.Users
                        .AsNoTracking()
                        .Where(u =>
                            (u.FullName != null && u.FullName.Contains(keyword)) ||
                            (u.PhoneNumber != null && u.PhoneNumber.Contains(keyword)) ||
                            (u.Email != null && u.Email.Contains(keyword)))
                        .Select(u => u.Id);

                    query = query.Where(x =>
                        (x.UserName != null &&
                         x.UserName.Contains(keyword)) ||

                        (x.FullName != null &&
                         x.FullName.Contains(keyword)) ||

                        (x.UserId != null &&
                         matchingUserIds.Contains(x.UserId)) ||

                        (x.Description != null &&
                         x.Description.Contains(keyword)) ||

                        (x.EntityName != null &&
                         x.EntityName.Contains(keyword)) ||

                        (x.EntityId != null &&
                         x.EntityId.Contains(keyword)) ||

                        (x.ErrorMessage != null &&
                         x.ErrorMessage.Contains(keyword)));
                }

                // -------------------------------------------------
                // LỌC NHÓM NGƯỜI DÙNG
                // Admin / Staff / Reader / Anonymous
                // -------------------------------------------------

                if (!string.IsNullOrWhiteSpace(filter.UserType))
                {
                    query = query.Where(x =>
                        x.UserType == filter.UserType);
                }

                // -------------------------------------------------
                // LỌC VAI TRÒ
                // -------------------------------------------------

                if (!string.IsNullOrWhiteSpace(filter.UserRole))
                {
                    query = query.Where(x =>
                        x.UserRole == filter.UserRole);
                }

                // -------------------------------------------------
                // LỌC PHÂN HỆ
                // -------------------------------------------------

                if (!string.IsNullOrWhiteSpace(filter.Module))
                {
                    query = query.Where(x =>
                        x.Module == filter.Module);
                }

                // -------------------------------------------------
                // LỌC HÀNH ĐỘNG
                // -------------------------------------------------

                if (!string.IsNullOrWhiteSpace(filter.Action))
                {
                    query = query.Where(x =>
                        x.Action == filter.Action);
                }

                // -------------------------------------------------
                // LỌC TRẠNG THÁI
                // -------------------------------------------------

                if (filter.IsSuccess.HasValue)
                {
                    query = query.Where(x =>
                        x.IsSuccess == filter.IsSuccess.Value);
                }

                // -------------------------------------------------
                // LỌC TỪ NGÀY
                // Ngày được chọn theo giờ Việt Nam.
                // Chuyển sang UTC trước khi truy vấn database.
                // -------------------------------------------------

                if (filter.FromDate.HasValue)
                {
                    var fromDateUtc = VietnamDateToUtc(
                        filter.FromDate.Value);

                    query = query.Where(x =>
                        x.CreatedAt >= fromDateUtc);
                }

                // -------------------------------------------------
                // LỌC ĐẾN NGÀY
                // Dùng mốc đầu ngày kế tiếp để bao gồm toàn bộ
                // thời gian của ngày kết thúc.
                // -------------------------------------------------

                if (filter.ToDate.HasValue)
                {
                    var toDateExclusiveUtc = VietnamDateToUtc(
                        filter.ToDate.Value.Date.AddDays(1));

                    query = query.Where(x =>
                        x.CreatedAt < toDateExclusiveUtc);
                }

                // -------------------------------------------------
                // ĐẾM TỔNG SỐ BẢN GHI
                // -------------------------------------------------

                var totalRecords = await query.CountAsync(
                    cancellationToken);

                var totalPages = totalRecords == 0
                    ? 0
                    : (int)Math.Ceiling(
                        totalRecords / (double)filter.PageSize);

                // Đảm bảo trang hiện tại không vượt quá số trang.
                if (totalPages > 0 && filter.Page > totalPages)
                {
                    filter.Page = totalPages;
                }

                if (totalPages == 0)
                {
                    filter.Page = 1;
                }

                // -------------------------------------------------
                // LẤY DỮ LIỆU PHÂN TRANG
                // -------------------------------------------------

                var items = await query
                    .OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id)
                    .Skip((filter.Page - 1) * filter.PageSize)
                    .Take(filter.PageSize)
                    .ToListAsync(cancellationToken);

                // Bổ sung tên người thực hiện cho các bản ghi cũ
                // và các API trước đây chỉ ghi UserId.
                await PopulateActorDisplayAsync(items, cancellationToken);

                // -------------------------------------------------
                // TẠO VIEWMODEL
                // -------------------------------------------------

                var model = new ActivityLogsIndexViewModel
                {
                    Filter = filter,

                    Items = items,

                    ModuleOptions = filterOptions.Modules,
                    ActionOptions = filterOptions.Actions,

                    CurrentPage = filter.Page,
                    PageSize = filter.PageSize,

                    TotalRecords = totalRecords,
                    TotalPages = totalPages
                };

                return View(model);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi truy vấn nhật ký hoạt động.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "Không thể tải nhật ký hoạt động. Vui lòng thử lại sau.");
            }
        }


        // =========================================================
        // XUẤT EXCEL - TOÀN BỘ BẢN GHI THEO ĐIỀU KIỆN LỌC
        // GET: /ActivityLogs/ExportExcel
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> ExportExcel(
            [FromQuery] ActivityLogFilterViewModel filter,
            CancellationToken cancellationToken)
        {
            try
            {
                filter ??= new ActivityLogFilterViewModel();

                filter.Keyword = filter.Keyword?.Trim();
                filter.UserType = filter.UserType?.Trim();
                filter.UserRole = filter.UserRole?.Trim();
                filter.Module = filter.Module?.Trim();
                filter.Action = filter.Action?.Trim();

                if (filter.FromDate.HasValue &&
                    filter.ToDate.HasValue &&
                    filter.FromDate.Value.Date > filter.ToDate.Value.Date)
                    return BadRequest("Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu.");

                IQueryable<ActivityLog> query = _context.ActivityLogs.AsNoTracking();

                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    var keyword = filter.Keyword;
                    var matchingUserIds = _context.Users.AsNoTracking()
                        .Where(u =>
                            (u.FullName != null && u.FullName.Contains(keyword)) ||
                            (u.PhoneNumber != null && u.PhoneNumber.Contains(keyword)) ||
                            (u.Email != null && u.Email.Contains(keyword)))
                        .Select(u => u.Id);

                    query = query.Where(x =>
                        (x.UserName != null && x.UserName.Contains(keyword)) ||
                        (x.FullName != null && x.FullName.Contains(keyword)) ||
                        (x.UserId != null && matchingUserIds.Contains(x.UserId)) ||
                        (x.Description != null && x.Description.Contains(keyword)) ||
                        (x.EntityName != null && x.EntityName.Contains(keyword)) ||
                        (x.EntityId != null && x.EntityId.Contains(keyword)) ||
                        (x.ErrorMessage != null && x.ErrorMessage.Contains(keyword)));
                }

                if (!string.IsNullOrWhiteSpace(filter.UserType))
                    query = query.Where(x => x.UserType == filter.UserType);
                if (!string.IsNullOrWhiteSpace(filter.UserRole))
                    query = query.Where(x => x.UserRole == filter.UserRole);
                if (!string.IsNullOrWhiteSpace(filter.Module))
                    query = query.Where(x => x.Module == filter.Module);
                if (!string.IsNullOrWhiteSpace(filter.Action))
                    query = query.Where(x => x.Action == filter.Action);
                if (filter.IsSuccess.HasValue)
                    query = query.Where(x => x.IsSuccess == filter.IsSuccess.Value);

                if (filter.FromDate.HasValue)
                {
                    var fromUtc = VietnamDateToUtc(filter.FromDate.Value);
                    query = query.Where(x => x.CreatedAt >= fromUtc);
                }

                if (filter.ToDate.HasValue)
                {
                    var toExclusiveUtc = VietnamDateToUtc(filter.ToDate.Value.Date.AddDays(1));
                    query = query.Where(x => x.CreatedAt < toExclusiveUtc);
                }

                // Không Skip/Take: xuất toàn bộ dữ liệu thỏa mãn bộ lọc.
                var logs = await query
                    .OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id)
                    .ToListAsync(cancellationToken);

                await PopulateActorDisplayAsync(logs, cancellationToken);

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add("Nhat ky hoat dong");
                const int headerRow = 8;
                const int firstDataRow = headerRow + 1;
                var nowVietnam = DateTime.UtcNow.AddHours(VietnamUtcOffsetHours);

                ws.Range("A1:S1").Merge();
                ws.Cell("A1").Value = "THƯ VIỆN ĐIỆN TỬ TỈNH PHÚ THỌ";
                ws.Cell("A1").Style.Font.Bold = true;
                ws.Cell("A1").Style.Font.FontSize = 14;
                ws.Cell("A1").Style.Font.FontColor = XLColor.FromHtml("#1D4ED8");
                ws.Cell("A1").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Range("A2:S2").Merge();
                ws.Cell("A2").Value = "BÁO CÁO GIÁM SÁT HOẠT ĐỘNG";
                ws.Cell("A2").Style.Font.Bold = true;
                ws.Cell("A2").Style.Font.FontSize = 18;
                ws.Cell("A2").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Range("A3:S3").Merge();
                ws.Cell("A3").Value = $"Thời điểm xuất báo cáo: {nowVietnam:dd/MM/yyyy HH:mm:ss}";
                ws.Cell("A3").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Range("A4:S4").Merge();
                ws.Cell("A4").Value =
                    $"Tổng số bản ghi: {logs.Count:N0} | Thành công: {logs.Count(x => x.IsSuccess):N0} | Thất bại: {logs.Count(x => !x.IsSuccess):N0}";
                ws.Cell("A4").Style.Font.Bold = true;
                ws.Cell("A4").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                ws.Range("A5:S5").Merge();
                ws.Cell("A5").Value =
                    $"Bộ lọc: Từ ngày {(filter.FromDate.HasValue ? filter.FromDate.Value.ToString("dd/MM/yyyy") : "—")} " +
                    $"đến {(filter.ToDate.HasValue ? filter.ToDate.Value.ToString("dd/MM/yyyy") : "—")}; " +
                    $"Từ khóa: {(!string.IsNullOrWhiteSpace(filter.Keyword) ? filter.Keyword : "Tất cả")}; " +
                    $"Nhóm: {(!string.IsNullOrWhiteSpace(filter.UserType) ? filter.UserType : "Tất cả")}; " +
                    $"Vai trò: {(!string.IsNullOrWhiteSpace(filter.UserRole) ? filter.UserRole : "Tất cả")}";
                ws.Range("A5:S5").Style.Alignment.WrapText = true;

                ws.Range("A6:S6").Merge();
                ws.Cell("A6").Value =
                    $"Phân hệ: {filter.Module ?? "Tất cả"} | Hoạt động: {filter.Action ?? "Tất cả"} | Trạng thái: " +
                    (filter.IsSuccess.HasValue ? (filter.IsSuccess.Value ? "Thành công" : "Thất bại") : "Tất cả");

                var headers = new[]
                {
                    "STT", "ID nhật ký", "Thời gian (VN)", "Họ và tên",
                    "Tài khoản / SĐT / Email", "User ID", "Nhóm người dùng",
                    "Vai trò", "Hành động", "Phân hệ", "Mô tả hoạt động",
                    "Loại đối tượng", "ID đối tượng", "Tên đối tượng",
                    "Địa chỉ IP", "Phương thức HTTP", "Đường dẫn yêu cầu",
                    "Trạng thái", "Thông tin lỗi"
                };

                for (var c = 0; c < headers.Length; c++)
                    ws.Cell(headerRow, c + 1).Value = headers[c];

                var header = ws.Range(headerRow, 1, headerRow, headers.Length);
                header.Style.Font.Bold = true;
                header.Style.Font.FontColor = XLColor.White;
                header.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
                header.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                header.Style.Alignment.WrapText = true;
                header.Style.Border.BottomBorder = XLBorderStyleValues.Medium;

                var row = firstDataRow;
                var index = 1;
                foreach (var log in logs)
                {
                    var vietnamTime = DateTime.SpecifyKind(log.CreatedAt, DateTimeKind.Utc)
                        .AddHours(VietnamUtcOffsetHours);

                    ws.Cell(row, 1).Value = index++;
                    ws.Cell(row, 2).Value = log.Id;
                    ws.Cell(row, 3).Value = vietnamTime;
                    ws.Cell(row, 3).Style.DateFormat.Format = "dd/MM/yyyy HH:mm:ss";
                    ws.Cell(row, 4).Value = log.FullName ?? "";
                    ws.Cell(row, 5).Value = log.UserName ?? "";
                    ws.Cell(row, 6).Value = log.UserId ?? "";
                    ws.Cell(row, 7).Value = log.UserType ?? "";
                    ws.Cell(row, 8).Value = log.UserRole ?? "";
                    ws.Cell(row, 9).Value = log.Action ?? "";
                    ws.Cell(row, 10).Value = log.Module ?? "";
                    ws.Cell(row, 11).Value = log.Description ?? "";
                    ws.Cell(row, 12).Value = log.EntityType ?? "";
                    ws.Cell(row, 13).Value = log.EntityId ?? "";
                    ws.Cell(row, 14).Value = log.EntityName ?? "";
                    ws.Cell(row, 15).Value = log.IpAddress ?? "";
                    ws.Cell(row, 16).Value = log.HttpMethod ?? "";
                    ws.Cell(row, 17).Value = log.RequestPath ?? "";
                    ws.Cell(row, 18).Value = log.IsSuccess ? "Thành công" : "Thất bại";
                    ws.Cell(row, 19).Value = log.ErrorMessage ?? "";

                    if (!log.IsSuccess)
                    {
                        ws.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor =
                            XLColor.FromHtml("#FEF2F2");
                        ws.Cell(row, 18).Style.Font.FontColor = XLColor.FromHtml("#B91C1C");
                        ws.Cell(row, 18).Style.Font.Bold = true;
                    }
                    else
                    {
                        ws.Cell(row, 18).Style.Font.FontColor = XLColor.FromHtml("#047857");
                        if (row % 2 == 0)
                            ws.Range(row, 1, row, headers.Length).Style.Fill.BackgroundColor =
                                XLColor.FromHtml("#F8FAFC");
                    }
                    row++;
                }

                var lastDataRow = Math.Max(headerRow, row - 1);
                var tableRange = ws.Range(headerRow, 1, lastDataRow, headers.Length);
                tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                tableRange.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");
                tableRange.Style.Border.OutsideBorderColor = XLColor.FromHtml("#CBD5E1");
                tableRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

                if (logs.Count > 0)
                    tableRange.SetAutoFilter();

                ws.SheetView.FreezeRows(headerRow);
                ws.Row(headerRow).Height = 34;
                if (logs.Count > 0)
                    ws.Rows(firstDataRow, lastDataRow).Style.Alignment.WrapText = true;

                double[] widths = { 8, 13, 21, 24, 25, 38, 20, 18, 25, 25, 45, 20, 25, 30, 18, 16, 38, 16, 40 };
                for (var i = 0; i < widths.Length; i++)
                    ws.Column(i + 1).Width = widths[i];

                ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
                ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
                ws.PageSetup.PagesWide = 1;
                ws.PageSetup.PagesTall = 0;
                ws.PageSetup.Margins.Top = 0.5;
                ws.PageSetup.Margins.Bottom = 0.5;
                ws.PageSetup.Margins.Left = 0.25;
                ws.PageSetup.Margins.Right = 0.25;
                ws.PageSetup.SetRowsToRepeatAtTop(headerRow, headerRow);

                ws.Range("A1:S6").Style.Font.FontName = "Arial";
                ws.Range(headerRow, 1, lastDataRow, headers.Length).Style.Font.FontName = "Arial";

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);
                var fileName = $"NhatKyHoatDong_{nowVietnam:yyyyMMdd_HHmmss}.xlsx";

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
                _logger.LogError(ex, "Lỗi khi xuất Excel nhật ký hoạt động.");
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "Không thể xuất Excel nhật ký hoạt động. Vui lòng thử lại sau.");
            }
        }

        // =========================================================
        // CHUẨN HÓA JSON NHẬT KÝ ĐỂ HIỂN THỊ
        // =========================================================

        /// <summary>
        /// Chuẩn hóa JSON có thể đã bị serialize lồng nhiều lần.
        /// Chỉ xử lý dữ liệu trong bộ nhớ để hiển thị; không cập nhật database.
        /// </summary>
        private static string? NormalizeAuditJson(string? rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
                return null;

            try
            {
                using var firstDocument = System.Text.Json.JsonDocument.Parse(rawJson);
                var currentJson = rawJson.Trim();

                // Nếu JSON gốc là một chuỗi chứa JSON khác,
                // tiếp tục giải mã tối đa 3 lớp để tránh dữ liệu lỗi/vòng lặp.
                for (var i = 0; i < 3; i++)
                {
                    using var document = System.Text.Json.JsonDocument.Parse(currentJson);

                    if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.String)
                    {
                        return System.Text.Json.JsonSerializer.Serialize(
                            document.RootElement,
                            new System.Text.Json.JsonSerializerOptions
                            {
                                WriteIndented = true,
                                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                            });
                    }

                    var nested = document.RootElement.GetString();

                    if (string.IsNullOrWhiteSpace(nested))
                        return "null";

                    try
                    {
                        // Chỉ chuyển sang lớp tiếp theo nếu nội dung chuỗi
                        // thực sự là một JSON hợp lệ.
                        using var nestedDocument = System.Text.Json.JsonDocument.Parse(nested);
                        currentJson = nested;
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        // Đây là chuỗi văn bản bình thường, không phải JSON lồng.
                        return System.Text.Json.JsonSerializer.Serialize(
                            nested,
                            new System.Text.Json.JsonSerializerOptions
                            {
                                WriteIndented = true,
                                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                            });
                    }
                }

                // Sau số lớp tối đa, vẫn cố định dạng lớp hiện tại.
                using var finalDocument = System.Text.Json.JsonDocument.Parse(currentJson);

                return System.Text.Json.JsonSerializer.Serialize(
                    finalDocument.RootElement,
                    new System.Text.Json.JsonSerializerOptions
                    {
                        WriteIndented = true,
                        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                    });
            }
            catch (System.Text.Json.JsonException)
            {
                // Không làm mất dữ liệu nếu bản ghi cũ không phải JSON hợp lệ.
                return rawJson;
            }
            catch
            {
                return rawJson;
            }
        }

        // =========================================================
        // CHI TIẾT NHẬT KÝ
        // GET: /ActivityLogs/Details/123
        // =========================================================

        [HttpGet]
        public async Task<IActionResult> Details(
            long id,
            CancellationToken cancellationToken)
        {
            if (id <= 0)
            {
                return BadRequest();
            }

            try
            {
                var activityLog = await _context.ActivityLogs
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.Id == id,
                        cancellationToken);

                if (activityLog == null)
                {
                    return NotFound();
                }

                await PopulateActorDisplayAsync(
                    new[] { activityLog },
                    cancellationToken);

                // Giữ nguyên bản gốc để View có thể cung cấp mục đối chiếu kiểm toán.
                // Việc chuẩn hóa chỉ áp dụng trên entity detached do AsNoTracking(),
                // không ghi ngược vào database.
                ViewBag.RawOldValues = activityLog.OldValues;
                ViewBag.RawNewValues = activityLog.NewValues;

                // Chuẩn hóa JSON lồng để giao diện cũ/mới đều có thể đọc được.
                activityLog.OldValues = NormalizeAuditJson(activityLog.OldValues);
                activityLog.NewValues = NormalizeAuditJson(activityLog.NewValues);

                return View(activityLog);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi xem chi tiết nhật ký hoạt động. Id: {Id}",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "Không thể tải chi tiết nhật ký hoạt động.");
            }
        }
    }
}
