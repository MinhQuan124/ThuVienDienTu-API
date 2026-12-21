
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
    /// <summary>
    /// Quản lý kho lưu trữ tài liệu trong khu vực quản trị.
    ///
    /// Chức năng:
    /// - Danh sách kho.
    /// - Tìm kiếm theo mã, tên, vị trí và người quản lý.
    /// - Lọc kho đang hoạt động / ngừng hoạt động.
    /// - Phân trang.
    /// - Thêm kho.
    /// - Chỉnh sửa thông tin kho.
    /// - Bật / tắt trạng thái kho.
    ///
    /// Lưu ý:
    /// - Không xóa vật lý kho.
    /// - Không tạo bản ghi bản sao sách vật lý.
    /// - Không tác động đến BookReadingSlots.
    /// </summary>
    public class WarehousesController : StaffBaseController
    {
        private const int PageSize = 10;

        private const int MaxSearchLength = 200;

        private readonly AppDbContext _context;
        private readonly ILogger<WarehousesController> _logger;
        private readonly IActivityLogService _activityLogService;

        public WarehousesController(
            AppDbContext context,
            ILogger<WarehousesController> logger,
            IActivityLogService activityLogService)
        {
            _context = context;
            _logger = logger;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // NORMALIZE
        // =========================================================

        private static void NormalizeWarehouse(Warehouse model)
        {
            model.Code = (model.Code ?? string.Empty)
                .Trim()
                .ToUpperInvariant();

            model.Name = (model.Name ?? string.Empty).Trim();

            model.Description = NormalizeOptional(model.Description);
            model.Location = NormalizeOptional(model.Location);
            model.ManagerName = NormalizeOptional(model.ManagerName);

            // Ký hiệu ĐKCB thuộc riêng từng kho, ví dụ CA, CB.
            model.AccessionPrefix = (model.AccessionPrefix ?? string.Empty)
                .Trim()
                .ToUpperInvariant();

            // Không tự sửa các giá trị số không hợp lệ.
            // Để ValidateAccessionSettings trả lỗi rõ ràng cho người nhập.
        }

        private static string? NormalizeOptional(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            return value.Trim();
        }

        // =========================================================
        // VALIDATE ACCESSION NUMBER CONFIGURATION
        // =========================================================

        private void ValidateAccessionSettings(Warehouse model)
        {
            if (string.IsNullOrWhiteSpace(model.AccessionPrefix))
            {
                ModelState.AddModelError(
                    nameof(model.AccessionPrefix),
                    "Vui lòng nhập ký hiệu ĐKCB của kho.");
            }
            else if (model.AccessionPrefix.Length > 12 ||
                     !System.Text.RegularExpressions.Regex.IsMatch(
                         model.AccessionPrefix,
                         @"^[A-Z0-9]{1,12}$"))
            {
                ModelState.AddModelError(
                    nameof(model.AccessionPrefix),
                    "Ký hiệu ĐKCB chỉ gồm chữ cái A-Z và chữ số 0-9, tối đa 12 ký tự.");
            }

            if (model.NextAccessionNumber < 1)
            {
                ModelState.AddModelError(
                    nameof(model.NextAccessionNumber),
                    "Số tiếp theo phải lớn hơn hoặc bằng 1.");
            }

            if (model.AccessionNumberLength < 4 ||
                model.AccessionNumberLength > 12)
            {
                ModelState.AddModelError(
                    nameof(model.AccessionNumberLength),
                    "Độ dài phần số phải từ 4 đến 12 chữ số.");
            }

            // Bảo đảm số tiếp theo còn biểu diễn được bằng độ dài đã cấu hình.
            // Dùng phép nhân số nguyên để tránh sai số làm tròn của Math.Pow.
            if (model.AccessionNumberLength >= 1 &&
                model.AccessionNumberLength <= 12)
            {
                long maxValue = 1;
                for (var i = 0; i < model.AccessionNumberLength; i++)
                    maxValue *= 10;

                maxValue--;

                if (model.NextAccessionNumber > maxValue)
                {
                    ModelState.AddModelError(
                        nameof(model.NextAccessionNumber),
                        $"Số tiếp theo vượt quá giới hạn {model.AccessionNumberLength} chữ số.");
                }
            }
        }

        // Kiểm tra ký hiệu ĐKCB đã được kho khác sử dụng hay chưa.
        // Unique index trong database vẫn là lớp bảo vệ cuối cùng khi có
        // hai yêu cầu tạo/cập nhật đồng thời.
        private async Task<bool> AccessionPrefixExistsAsync(
            string? prefix,
            string? excludeWarehouseId = null,
            CancellationToken cancellationToken = default)
        {
            prefix = (prefix ?? string.Empty).Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(prefix))
                return false;

            var query = _context.Warehouses
                .AsNoTracking()
                .Where(w => w.AccessionPrefix == prefix);

            if (!string.IsNullOrWhiteSpace(excludeWarehouseId))
                query = query.Where(w => w.Id != excludeWarehouseId);

            return await query.AnyAsync(cancellationToken);
        }

        // =========================================================
        // ACTIVITY LOG
        // =========================================================

        private async Task LogWarehouseActivityAsync(
            string action,
            string description,
            Warehouse warehouse,
            object? oldValues = null,
            object? newValues = null,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await _activityLogService.LogAsync(
                    new ActivityLogRequest
                    {
                        UserId = User.FindFirstValue(
                            ClaimTypes.NameIdentifier),

                        UserName = User.Identity?.Name,

                        FullName = User.FindFirstValue("FullName"),

                        UserRole = User.FindFirstValue(
                            ClaimTypes.Role),

                        Action = action,

                        Module = "Warehouses",

                        Description = description,

                        EntityType = "Warehouse",

                        EntityId = warehouse.Id,

                        EntityName = warehouse.Name,

                        OldValues = oldValues,

                        NewValues = newValues,

                        IsSuccess = true
                    },
                    cancellationToken);
            }
            catch (Exception ex)
            {
                // Không để lỗi ghi nhật ký làm mất thao tác
                // tạo hoặc cập nhật kho đã lưu thành công.
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký quản lý kho. WarehouseId: {WarehouseId}",
                    warehouse.Id);
            }
        }

        // =========================================================
        // SNAPSHOT
        // =========================================================

        private static object CreateSnapshot(Warehouse warehouse)
        {
            return new
            {
                warehouse.Id,
                warehouse.Code,
                warehouse.Name,
                warehouse.Description,
                warehouse.Location,
                warehouse.ManagerName,
                warehouse.AccessionPrefix,
                warehouse.NextAccessionNumber,
                warehouse.AccessionNumberLength,
                warehouse.IsActive,
                warehouse.CreatedAt,
                warehouse.UpdatedAt
            };
        }

        // =========================================================
        // INDEX
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Warehouses.View")]
        public async Task<IActionResult> Index(
            string? keyword,
            string? status,
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            keyword = string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();

            if (keyword?.Length > MaxSearchLength)
            {
                keyword = keyword[..MaxSearchLength];
            }

            status = status?.Trim().ToLowerInvariant();

            if (status != "active" && status != "inactive")
            {
                status = null;
            }

            var query = _context.Warehouses
                .AsNoTracking()
                .AsQueryable();

            // -----------------------------------------------------
            // SEARCH
            // -----------------------------------------------------

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var search = keyword;

                query = query.Where(w =>
                    w.Code.Contains(search) ||
                    w.Name.Contains(search) ||
                    (w.Location != null &&
                     w.Location.Contains(search)) ||
                    (w.ManagerName != null &&
                     w.ManagerName.Contains(search)));
            }

            // -----------------------------------------------------
            // FILTER STATUS
            // -----------------------------------------------------

            if (status == "active")
            {
                query = query.Where(w => w.IsActive);
            }
            else if (status == "inactive")
            {
                query = query.Where(w => !w.IsActive);
            }

            // -----------------------------------------------------
            // STATISTICS
            // -----------------------------------------------------

            var totalItems = await query.CountAsync(
                cancellationToken);

            var totalPages = totalItems == 0
                ? 0
                : (int)Math.Ceiling(
                    totalItems / (double)PageSize);

            if (totalPages > 0 && page > totalPages)
            {
                page = totalPages;
            }

            // -----------------------------------------------------
            // DATA
            // -----------------------------------------------------

            var data = await query
                .OrderByDescending(w => w.IsActive)
                .ThenBy(w => w.Name)
                .ThenBy(w => w.Code)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

            // Tổng số đầu sách đang gắn với từng kho trong trang hiện tại.
            // Chỉ thống kê Book.WarehouseId, không tạo bản sao sách vật lý.
            var warehouseIds = data.Select(w => w.Id).ToList();

            var bookCounts = warehouseIds.Count == 0
                ? new Dictionary<string, int>()
                : await _context.Books
                    .AsNoTracking()
                    .Where(b => b.WarehouseId != null &&
                                warehouseIds.Contains(b.WarehouseId))
                    .GroupBy(b => b.WarehouseId!)
                    .Select(g => new
                    {
                        WarehouseId = g.Key,
                        Count = g.Count()
                    })
                    .ToDictionaryAsync(
                        x => x.WarehouseId,
                        x => x.Count,
                        cancellationToken);

            // -----------------------------------------------------
            // SUMMARY
            // -----------------------------------------------------

            var activeCount = await _context.Warehouses
                .AsNoTracking()
                .CountAsync(w => w.IsActive, cancellationToken);

            var inactiveCount = await _context.Warehouses
                .AsNoTracking()
                .CountAsync(w => !w.IsActive, cancellationToken);

            ViewBag.TotalItems = totalItems;
            ViewBag.TotalPages = totalPages;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = PageSize;

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;

            ViewBag.ActiveCount = activeCount;
            ViewBag.InactiveCount = inactiveCount;
            ViewBag.BookCounts = bookCounts;

            return View(data);
        }

        // =========================================================
        // CREATE - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Warehouses.Create")]
        public IActionResult Create()
        {
            return View(new Warehouse
            {
                IsActive = true,
                AccessionPrefix = string.Empty,
                NextAccessionNumber = 1,
                AccessionNumberLength = 6
            });
        }

        // =========================================================
        // CREATE - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Warehouses.Create")]
        public async Task<IActionResult> Create(
            Warehouse model,
            CancellationToken cancellationToken = default)
        {
            NormalizeWarehouse(model);

            // Prefix được chuẩn hóa chữ hoa trước khi kiểm tra.
            // ValidateAccessionSettings sẽ kiểm tra lại giá trị đã chuẩn hóa.
            ModelState.Remove(nameof(model.AccessionPrefix));

            // ID luôn được tạo ở server.
            model.Id = Guid.NewGuid().ToString();

            // Không nhận ngày tạo từ client.
            model.CreatedAt = DateTime.UtcNow;
            model.UpdatedAt = null;

            ValidateAccessionSettings(model);

            if (await AccessionPrefixExistsAsync(
                    model.AccessionPrefix,
                    cancellationToken: cancellationToken))
            {
                ModelState.AddModelError(
                    nameof(model.AccessionPrefix),
                    "Ký hiệu ĐKCB này đã được sử dụng bởi một kho khác.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // -----------------------------------------------------
            // DUPLICATE CODE CHECK
            // -----------------------------------------------------

            var codeExists = await _context.Warehouses
                .AsNoTracking()
                .AnyAsync(
                    w => w.Code.ToUpper() == model.Code,
                    cancellationToken);

            if (codeExists)
            {
                ModelState.AddModelError(
                    nameof(model.Code),
                    "Mã kho đã tồn tại. Vui lòng sử dụng mã khác.");

                return View(model);
            }

            try
            {
                _context.Warehouses.Add(model);

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogWarehouseActivityAsync(
                    action: "Create",
                    description: $"Tạo kho mới: {model.Code} - {model.Name}",
                    warehouse: model,
                    newValues: CreateSnapshot(model),
                    cancellationToken: cancellationToken);

                TempData["Success"] =
                    $"Đã tạo kho '{model.Name}' thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi tạo kho {WarehouseCode}",
                    model.Code);

                ModelState.AddModelError(
                    nameof(model.Code),
                    "Không thể lưu kho. Mã kho hoặc ký hiệu ĐKCB có thể đã được sử dụng, hoặc dữ liệu không hợp lệ.");

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi không xác định khi tạo kho.");

                ModelState.AddModelError(
                    string.Empty,
                    "Đã xảy ra lỗi khi tạo kho. Vui lòng thử lại.");

                return View(model);
            }
        }

        // =========================================================
        // EDIT - GET
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Warehouses.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "Mã kho không hợp lệ.";
                return RedirectToAction(nameof(Index));
            }

            var warehouse = await _context.Warehouses
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    w => w.Id == id,
                    cancellationToken);

            if (warehouse == null)
            {
                TempData["Error"] = "Không tìm thấy kho cần chỉnh sửa.";
                return RedirectToAction(nameof(Index));
            }

            return View(warehouse);
        }

        // =========================================================
        // EDIT - POST
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Warehouses.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            Warehouse model,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id) ||
                !string.Equals(id, model.Id, StringComparison.Ordinal))
            {
                return BadRequest("Thông tin kho không hợp lệ.");
            }

            NormalizeWarehouse(model);

            // Prefix được chuẩn hóa chữ hoa trước khi kiểm tra.
            // ValidateAccessionSettings sẽ kiểm tra lại giá trị đã chuẩn hóa.
            ModelState.Remove(nameof(model.AccessionPrefix));

            // Không cho client tự thay đổi các trường hệ thống.
            ModelState.Remove(nameof(model.Id));
            ModelState.Remove(nameof(model.CreatedAt));
            ModelState.Remove(nameof(model.UpdatedAt));
            ModelState.Remove(nameof(model.IsActive));

            var warehouse = await _context.Warehouses
                .FirstOrDefaultAsync(
                    w => w.Id == id,
                    cancellationToken);

            if (warehouse == null)
            {
                TempData["Error"] = "Kho không còn tồn tại.";
                return RedirectToAction(nameof(Index));
            }

            // Trạng thái và ngày hệ thống luôn lấy từ database.
            model.IsActive = warehouse.IsActive;
            model.CreatedAt = warehouse.CreatedAt;
            model.UpdatedAt = warehouse.UpdatedAt;

            // Không cho lùi bộ đếm để tránh cấp trùng mã ĐKCB đã phát hành.
            if (model.NextAccessionNumber < warehouse.NextAccessionNumber)
            {
                ModelState.AddModelError(
                    nameof(model.NextAccessionNumber),
                    $"Không được giảm số tiếp theo thấp hơn {warehouse.NextAccessionNumber}.");
                model.NextAccessionNumber = warehouse.NextAccessionNumber;
            }

            ValidateAccessionSettings(model);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // -----------------------------------------------------
            // DUPLICATE CODE CHECK
            // -----------------------------------------------------

            var codeExists = await _context.Warehouses
                .AsNoTracking()
                .AnyAsync(
                    w => w.Id != id &&
                         w.Code.ToUpper() == model.Code,
                    cancellationToken);

            if (codeExists)
            {
                ModelState.AddModelError(
                    nameof(model.Code),
                    "Mã kho đã được sử dụng bởi một kho khác.");

                model.IsActive = warehouse.IsActive;
                model.CreatedAt = warehouse.CreatedAt;
                model.UpdatedAt = warehouse.UpdatedAt;

                return View(model);
            }

            var prefixExists = await AccessionPrefixExistsAsync(
                model.AccessionPrefix,
                excludeWarehouseId: id,
                cancellationToken: cancellationToken);

            if (prefixExists)
            {
                ModelState.AddModelError(
                    nameof(model.AccessionPrefix),
                    "Ký hiệu ĐKCB này đã được sử dụng bởi một kho khác.");

                model.IsActive = warehouse.IsActive;
                model.CreatedAt = warehouse.CreatedAt;
                model.UpdatedAt = warehouse.UpdatedAt;

                return View(model);
            }

            var oldValues = CreateSnapshot(warehouse);

            try
            {
                // Chỉ cập nhật các trường nghiệp vụ được phép.
                warehouse.Code = model.Code;
                warehouse.Name = model.Name;
                warehouse.Description = model.Description;
                warehouse.Location = model.Location;
                warehouse.ManagerName = model.ManagerName;

                // Cấu hình ĐKCB áp dụng cho các mã được cấp từ thời điểm này.
                // Các mã đã cấp cho sách trước đó được lưu cố định trên Book,
                // không tự thay đổi khi đổi ký hiệu hoặc định dạng.
                warehouse.AccessionPrefix = model.AccessionPrefix;
                warehouse.NextAccessionNumber = model.NextAccessionNumber;
                warehouse.AccessionNumberLength = model.AccessionNumberLength;

                // Trạng thái được quản lý riêng bằng ToggleStatus.
                // Không lấy IsActive từ form Edit để tránh ghi đè.
                warehouse.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogWarehouseActivityAsync(
                    action: "Update",
                    description: $"Cập nhật thông tin kho: {warehouse.Code} - {warehouse.Name}",
                    warehouse: warehouse,
                    oldValues: oldValues,
                    newValues: CreateSnapshot(warehouse),
                    cancellationToken: cancellationToken);

                TempData["Success"] =
                    $"Đã cập nhật kho '{warehouse.Name}' thành công.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi cập nhật kho {WarehouseId}",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật kho. Mã kho hoặc ký hiệu ĐKCB có thể đã được sử dụng, hoặc dữ liệu không hợp lệ.");

                model.IsActive = warehouse.IsActive;
                model.CreatedAt = warehouse.CreatedAt;
                model.UpdatedAt = warehouse.UpdatedAt;

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi không xác định khi cập nhật kho {WarehouseId}",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Đã xảy ra lỗi khi cập nhật kho. Vui lòng thử lại.");

                model.IsActive = warehouse.IsActive;
                model.CreatedAt = warehouse.CreatedAt;
                model.UpdatedAt = warehouse.UpdatedAt;

                return View(model);
            }
        }

        // =========================================================
        // TOGGLE STATUS
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Warehouses.Edit")]
        public async Task<IActionResult> ToggleStatus(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã kho không hợp lệ."
                });
            }

            var warehouse = await _context.Warehouses
                .FirstOrDefaultAsync(
                    w => w.Id == id,
                    cancellationToken);

            if (warehouse == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy kho."
                });
            }

            var oldStatus = warehouse.IsActive;
            var newStatus = !oldStatus;

            try
            {
                warehouse.IsActive = newStatus;
                warehouse.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(
                    cancellationToken);

                await LogWarehouseActivityAsync(
                    action: newStatus
                        ? "Activate"
                        : "Deactivate",

                    description: newStatus
                        ? $"Kích hoạt kho: {warehouse.Code} - {warehouse.Name}"
                        : $"Ngừng hoạt động kho: {warehouse.Code} - {warehouse.Name}",

                    warehouse: warehouse,

                    oldValues: new
                    {
                        IsActive = oldStatus
                    },

                    newValues: new
                    {
                        IsActive = newStatus
                    },

                    cancellationToken: cancellationToken);

                return Json(new
                {
                    success = true,

                    isActive = warehouse.IsActive,

                    statusText = warehouse.IsActive
                        ? "Đang hoạt động"
                        : "Ngừng hoạt động",

                    message = warehouse.IsActive
                        ? "Đã kích hoạt kho thành công."
                        : "Đã ngừng hoạt động kho thành công."
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi thay đổi trạng thái kho {WarehouseId}",
                    id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Không thể cập nhật trạng thái kho."
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi không xác định khi thay đổi trạng thái kho {WarehouseId}",
                    id);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Đã xảy ra lỗi hệ thống."
                });
            }
        }


        // =========================================================
        // DETAILS
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:Warehouses.View")]
        public async Task<IActionResult> Details(
            string id,
            string? keyword,
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "Mã kho không hợp lệ.";
                return RedirectToAction(nameof(Index));
            }

            var warehouse = await _context.Warehouses
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    w => w.Id == id,
                    cancellationToken);

            if (warehouse == null)
            {
                TempData["Error"] = "Không tìm thấy kho.";
                return RedirectToAction(nameof(Index));
            }

            const int bookPageSize = 10;
            page = Math.Max(1, page);

            keyword = string.IsNullOrWhiteSpace(keyword)
                ? null
                : keyword.Trim();

            if (keyword?.Length > MaxSearchLength)
                keyword = keyword[..MaxSearchLength];

            // Chỉ hiển thị sách chưa bị xóa mềm và đang thuộc kho này.
            var booksQuery = _context.Books
                .AsNoTracking()
                .Where(b =>
                    b.WarehouseId == warehouse.Id &&
                    !b.IsDeleted);

            // Tìm kiếm theo tên sách, ISBN hoặc số ĐKCB.
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var search = keyword;

                booksQuery = booksQuery.Where(b =>
                    b.Title.Contains(search) ||
                    (b.Isbn != null && b.Isbn.Contains(search)) ||
                    (b.AccessionNumber != null &&
                     b.AccessionNumber.Contains(search)));
            }

            // Tổng số sách phù hợp.
            var totalBooks = await booksQuery.CountAsync(
                cancellationToken);

            var totalBookPages = totalBooks == 0
                ? 0
                : (int)Math.Ceiling(
                    totalBooks / (double)bookPageSize);

            if (totalBookPages > 0 && page > totalBookPages)
                page = totalBookPages;

            // Danh sách sách theo trang.
            var books = await booksQuery
                .OrderByDescending(b => b.CreatedAt)
                .ThenBy(b => b.Title)
                .Skip((page - 1) * bookPageSize)
                .Take(bookPageSize)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.Isbn,
                    b.AccessionNumber,

                    // Người thêm sách.
                    b.CreatedByName,
                    b.CreatedAt,

                    // Người chỉnh sửa gần nhất.
                    b.UpdatedByName,
                    b.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            // Tổng số đầu sách đang thuộc kho.
            ViewBag.BookCount = await _context.Books
                .AsNoTracking()
                .CountAsync(
                    b => b.WarehouseId == warehouse.Id &&
                         !b.IsDeleted,
                    cancellationToken);

            // Dữ liệu hiển thị.
            ViewBag.BookList = books;
            ViewBag.BookKeyword = keyword;
            ViewBag.BookCurrentPage = page;
            ViewBag.BookTotalPages = totalBookPages;
            ViewBag.BookTotalItems = totalBooks;
            ViewBag.BookPageSize = bookPageSize;

            return View(warehouse);
        }


        // =========================================================
        // REMOVE BOOK FROM WAREHOUSE
        // Chỉ gỡ liên kết kho; không xóa tài liệu và các nội dung liên quan.
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:Books.Edit")]
        public async Task<IActionResult> RemoveBookFromWarehouse(
            string warehouseId,
            string bookId,
            string? keyword,
            int page = 1,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);

            if (string.IsNullOrWhiteSpace(warehouseId) ||
                string.IsNullOrWhiteSpace(bookId))
            {
                TempData["Error"] = "Thông tin kho hoặc tài liệu không hợp lệ.";
                return RedirectToAction(nameof(Index));
            }

            var warehouse = await _context.Warehouses
                .FirstOrDefaultAsync(
                    w => w.Id == warehouseId,
                    cancellationToken);

            if (warehouse == null)
            {
                TempData["Error"] = "Không tìm thấy kho lưu trữ.";
                return RedirectToAction(nameof(Index));
            }

            var book = await _context.Books
                .FirstOrDefaultAsync(
                    b => b.Id == bookId &&
                         b.WarehouseId == warehouseId &&
                         !b.IsDeleted,
                    cancellationToken);

            if (book == null)
            {
                TempData["Error"] =
                    "Tài liệu không còn thuộc kho này hoặc đã được gỡ trước đó.";

                return RedirectToAction(
                    nameof(Details),
                    new { id = warehouseId, keyword, page });
            }

            var oldWarehouseId = book.WarehouseId;
            var oldAccessionNumber = book.AccessionNumber;
            var oldTitle = book.Title;

            try
            {
                // Chỉ gỡ liên kết giữa tài liệu và kho.
                // Giữ nguyên AccessionNumber: mã đã cấp không bị thu hồi
                // hoặc tái sử dụng cho một tài liệu khác.
                // Không xóa bản ghi Book, PDF, ảnh, trang đọc hay quan hệ dữ liệu.
                book.WarehouseId = null;
                book.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(cancellationToken);

                await LogWarehouseActivityAsync(
                    action: "RemoveBook",
                    description:
                        $"Gỡ tài liệu '{oldTitle}' khỏi kho '{warehouse.Code} - {warehouse.Name}'. " +
                        $"Số ĐKCB trước khi gỡ: {oldAccessionNumber ?? "Chưa có"}.",
                    warehouse: warehouse,
                    oldValues: new
                    {
                        BookId = book.Id,
                        BookTitle = oldTitle,
                        WarehouseId = oldWarehouseId,
                        AccessionNumber = oldAccessionNumber
                    },
                    newValues: new
                    {
                        BookId = book.Id,
                        BookTitle = oldTitle,
                        WarehouseId = (string?)null,
                        AccessionNumber = oldAccessionNumber
                    },
                    cancellationToken: cancellationToken);

                TempData["Success"] =
                    $"Đã gỡ '{oldTitle}' khỏi kho. Tài liệu, nội dung số và số ĐKCB {oldAccessionNumber ?? "đã cấp"} vẫn được giữ nguyên.";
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
                    "Lỗi gỡ tài liệu {BookId} khỏi kho {WarehouseId}",
                    bookId,
                    warehouseId);

                TempData["Error"] =
                    "Không thể gỡ tài liệu khỏi kho. Vui lòng kiểm tra lại trạng thái dữ liệu.";
            }

            return RedirectToAction(
                nameof(Details),
                new { id = warehouseId, keyword, page });
        }

    }
}
