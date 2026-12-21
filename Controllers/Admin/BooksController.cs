using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services.Books;
using ThuVienDienTuApi.Services.Books.Marc21;
using ThuVienDienTuApi.Services.Books.Search;
using ThuVienDienTuApi.ViewModels.Books;
using System.Security.Claims;
using System.Text.Json;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;


namespace ThuVienDienTuApi.Controllers.Admin
{
    public class BooksController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IMarc21Service _marc21Service;
        private readonly IBookSearchService _bookSearchService;
        private readonly IBookImportService _bookImportService;

        private readonly ILogger<BooksController> _logger;
        private readonly IActivityLogService _activityLogService;

        public BooksController(
     AppDbContext context,
     IWebHostEnvironment env,
     IMarc21Service marc21Service,
     ILogger<BooksController> logger,
     IBookSearchService bookSearchService,
     IBookImportService bookImportService,
     IActivityLogService activityLogService)
        {
            _context = context;
            _env = env;
            _marc21Service = marc21Service;
            _logger = logger;
            _bookSearchService = bookSearchService;
            _bookImportService = bookImportService;
            _activityLogService = activityLogService;
        }

        private async Task LogBookActivityAsync(
      string action,
      string description,
      Book book,
      object? oldValues = null,
      object? newValues = null,
      CancellationToken cancellationToken = default)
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
                        Module = "Books",
                        Description = description,

                        EntityType = "Book",
                        EntityId = book.Id,
                        EntityName = book.Title,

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
                    "Không thể ghi nhật ký hoạt động {Action} cho sách ID {BookId}",
                    action,
                    book.Id);
            }
        }

        // ============================================================
        // DANH SÁCH TÀI LIỆU - PRODUCTION OPTIMIZED
        // ============================================================

        [Authorize(Policy = "Permission:Books.View")]
        [HttpGet]
        public async Task<IActionResult> Index(
            string? keyword,
            string mode = "all",
            string? createdByName = null,
            DateTime? createdFrom = null,
            DateTime? createdTo = null,
            string? warehouseId = null,
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 10, 50);
            keyword = keyword?.Trim();
            mode = string.IsNullOrWhiteSpace(mode)
                ? "all"
                : mode.Trim().ToLowerInvariant();

            // Query toàn bộ tài liệu, dùng riêng cho thống kê.
            var allBooksQuery = _context.Books
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            // Query danh sách: hỗ trợ kết hợp từ khóa, người nhập,
            // khoảng ngày tạo tài liệu và kho lưu trữ hiện tại.
            IQueryable<Book> query = allBooksQuery;

            createdByName = createdByName?.Trim();
            warehouseId = warehouseId?.Trim();

            if (!string.IsNullOrWhiteSpace(createdByName))
            {
                query = query.Where(x => x.CreatedByName == createdByName);
            }

            if (createdFrom.HasValue)
            {
                var fromDate = createdFrom.Value.Date;
                query = query.Where(x => x.CreatedAt >= fromDate);
            }

            if (createdTo.HasValue)
            {
                // Dùng mốc đầu ngày kế tiếp để bao gồm toàn bộ ngày kết thúc.
                var toDateExclusive = createdTo.Value.Date.AddDays(1);
                query = query.Where(x => x.CreatedAt < toDateExclusive);
            }

            if (!string.IsNullOrWhiteSpace(warehouseId))
            {
                if (warehouseId == "__unassigned")
                    query = query.Where(x => x.WarehouseId == null || x.WarehouseId == "");
                else
                    query = query.Where(x => x.WarehouseId == warehouseId);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string pattern = $"%{keyword}%";

                switch (mode)
                {
                    case "title":
                        query = query.Where(x =>
                            x.Title != null && EF.Functions.Like(x.Title, pattern));
                        break;

                    case "author":
                        query = query.Where(x => x.BookAuthors.Any(ba =>
                            ba.Author != null && EF.Functions.Like(ba.Author.Name, pattern)));
                        break;

                    case "category":
                        query = query.Where(x => x.BookCategories.Any(bc =>
                            bc.Category != null && EF.Functions.Like(bc.Category.Name, pattern)));
                        break;

                    case "publisher":
                        query = query.Where(x => x.BookPublishers.Any(bp =>
                            bp.Publisher != null && EF.Functions.Like(bp.Publisher.Name, pattern)));
                        break;

                    case "isbn":
                        query = query.Where(x =>
                            x.Isbn != null && EF.Functions.Like(x.Isbn, pattern));
                        break;

                    case "subject":
                        query = query.Where(x => x.BookSubjects.Any(bs =>
                            bs.Subject != null && EF.Functions.Like(bs.Subject.Name, pattern)));
                        break;

                    default:
                        query = query.Where(x =>
                            (x.Title != null && EF.Functions.Like(x.Title, pattern))
                            || x.BookAuthors.Any(ba => ba.Author != null && EF.Functions.Like(ba.Author.Name, pattern))
                            || x.BookCategories.Any(bc => bc.Category != null && EF.Functions.Like(bc.Category.Name, pattern))
                            || x.BookPublishers.Any(bp => bp.Publisher != null && EF.Functions.Like(bp.Publisher.Name, pattern))
                            || (x.Isbn != null && EF.Functions.Like(x.Isbn, pattern))
                            || x.BookSubjects.Any(bs => bs.Subject != null && EF.Functions.Like(bs.Subject.Name, pattern)));
                        break;
                }
            }

            // Tổng số tài liệu khớp toàn bộ điều kiện lọc (không phụ thuộc phân trang).
            var totalBooks = await query.CountAsync(cancellationToken);

            // Thống kê riêng theo người nhập khi người dùng đã chọn một cán bộ.
            // Các chỉ số này tiếp tục tôn trọng khoảng ngày, kho và từ khóa đang lọc.
            var creatorPdfCount = 0;
            var creatorTextCount = 0;
            var creatorUnassignedWarehouseCount = 0;

            if (!string.IsNullOrWhiteSpace(createdByName))
            {
                creatorPdfCount = await query.CountAsync(x =>
                    x.SourceFilePath != null && x.SourceFilePath != ""
                    && x.SourceFileType != null
                    && x.SourceFileType.ToLower() == "pdf",
                    cancellationToken);

                creatorTextCount = await query.CountAsync(x =>
                    _context.Pages.Any(p => p.BookId == x.Id
                        && p.Content != null && p.Content != ""),
                    cancellationToken);

                creatorUnassignedWarehouseCount = await query.CountAsync(x =>
                    x.WarehouseId == null || x.WarehouseId == "",
                    cancellationToken);
            }

            var books = await query
                .Include(x => x.Author)
                .Include(x => x.Category)
                .Include(x => x.Publisher)
                .Include(x => x.Warehouse)
                .Include(x => x.BookAuthors).ThenInclude(x => x.Author)
                .Include(x => x.BookCategories).ThenInclude(x => x.Category)
                .Include(x => x.BookPublishers).ThenInclude(x => x.Publisher)
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            // Số trang: chỉ truy vấn các tài liệu đang hiển thị.
            var bookIds = books.Select(x => x.Id)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (bookIds.Count > 0)
            {
                var pageCounts = await _context.Pages
                    .AsNoTracking()
                    .Where(x => bookIds.Contains(x.BookId))
                    .GroupBy(x => x.BookId)
                    .Select(g => new { BookId = g.Key, TotalPages = g.Count() })
                    .ToDictionaryAsync(x => x.BookId, x => x.TotalPages, cancellationToken);

                foreach (var book in books)
                {
                    if ((!book.TotalPages.HasValue || book.TotalPages.Value <= 0)
                        && pageCounts.TryGetValue(book.Id, out var actualPageCount)
                        && actualPageCount > 0)
                    {
                        // Chỉ gán trên entity AsNoTracking để hiển thị, không lưu DB.
                        book.TotalPages = actualPageCount;
                    }
                }
            }

            // Thống kê toàn thư viện, không bị ảnh hưởng bởi tìm kiếm/phân trang.
            var totalItems = await allBooksQuery.CountAsync(cancellationToken);
            var totalEbooks = await allBooksQuery.CountAsync(x =>
                x.Type != null && x.Type.ToLower() == "ebook", cancellationToken);

            var totalTextContent = await allBooksQuery.CountAsync(x =>
                _context.Pages.Any(p => p.BookId == x.Id
                    && p.Content != null && p.Content != ""), cancellationToken);

            var totalPdfContent = await allBooksQuery.CountAsync(x =>
                x.SourceFilePath != null && x.SourceFilePath != ""
                && x.SourceFileType != null
                && x.SourceFileType.ToLower() == "pdf", cancellationToken);

            var totalViews = await allBooksQuery
                .Select(x => (long?)x.Views)
                .SumAsync(cancellationToken) ?? 0L;

            // Trạng thái nội dung cho các dòng của trang hiện tại.
            // Dùng ViewBag thay vì thêm thuộc tính không tồn tại vào Book.
            var textContentBookIds = bookIds.Count == 0
                ? new HashSet<string>()
                : (await _context.Pages.AsNoTracking()
                    .Where(p => bookIds.Contains(p.BookId)
                        && p.Content != null && p.Content != "")
                    .Select(p => p.BookId)
                    .Distinct()
                    .ToListAsync(cancellationToken))
                    .ToHashSet();

            var textContentByBook = books.ToDictionary(
                b => b.Id,
                b => textContentBookIds.Contains(b.Id));

            var pdfContentByBook = books.ToDictionary(
                b => b.Id,
                b => !string.IsNullOrWhiteSpace(b.SourceFilePath)
                    && string.Equals(b.SourceFileType, "pdf", StringComparison.OrdinalIgnoreCase));

            ViewBag.TextContentByBook = textContentByBook;
            ViewBag.PdfContentByBook = pdfContentByBook;

            ViewBag.Categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            ViewBag.Keyword = keyword ?? "";
            ViewBag.Mode = mode;
            ViewBag.CreatedByName = createdByName ?? "";
            ViewBag.CreatedFrom = createdFrom?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.CreatedTo = createdTo?.ToString("yyyy-MM-dd") ?? "";
            ViewBag.WarehouseId = warehouseId ?? "";

            // Danh sách người nhập lấy từ snapshot đã lưu trên tài liệu.
            ViewBag.CreatedByOptions = await allBooksQuery
                .Where(x => x.CreatedByName != null && x.CreatedByName != "")
                .Select(x => x.CreatedByName!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync(cancellationToken);

            ViewBag.WarehouseOptions = await _context.Warehouses
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Code + " - " + x.Name
                })
                .ToListAsync(cancellationToken);

            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = totalBooks == 0
                ? 0
                : (int)Math.Ceiling((double)totalBooks / pageSize);

            ViewBag.TotalItems = totalItems;
            ViewBag.TotalEbooks = totalEbooks;
            ViewBag.TotalTextContent = totalTextContent;
            ViewBag.TotalPdfContent = totalPdfContent;
            ViewBag.TotalViews = totalViews;

            // Thẻ thống kê năng suất nhập của cán bộ được chọn.
            ViewBag.HasCreatorFilter = !string.IsNullOrWhiteSpace(createdByName);
            ViewBag.CreatorBookCount = !string.IsNullOrWhiteSpace(createdByName) ? totalBooks : 0;
            ViewBag.CreatorPdfCount = creatorPdfCount;
            ViewBag.CreatorTextCount = creatorTextCount;
            ViewBag.CreatorUnassignedWarehouseCount = creatorUnassignedWarehouseCount;

            stopwatch.Stop();
            _logger.LogInformation(
                "BOOK INDEX: Page={Page}, PageSize={PageSize}, Keyword={Keyword}, Mode={Mode}, CreatedBy={CreatedBy}, From={From}, To={To}, Warehouse={Warehouse}, Total={Total}, Loaded={Loaded}, Time={Time}ms",
                page, pageSize, keyword, mode, createdByName, createdFrom, createdTo,
                warehouseId, totalBooks, books.Count, stopwatch.ElapsedMilliseconds);

            return View(books);
        }

        // ============================================================
        // XEM TRƯỚC SỐ ĐĂNG KÝ CÁ BIỆT THEO KHO
        // Chỉ xem trước, không tăng bộ đếm tại thời điểm gọi API.
        // ============================================================
        public async Task<IActionResult> PreviewAccessionNumber(
             string warehouseId,
             CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(warehouseId))
            {
                return BadRequest(new { success = false, message = "Vui lòng chọn kho lưu trữ." });
            }

            var warehouse = await _context.Warehouses
                .AsNoTracking()
                .Where(x => x.Id == warehouseId && x.IsActive)
                .Select(x => new
                {
                    x.AccessionPrefix,
                    x.NextAccessionNumber,
                    x.AccessionNumberLength
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (warehouse == null)
            {
                return NotFound(new { success = false, message = "Kho không tồn tại hoặc đã ngừng hoạt động." });
            }

            var prefix = warehouse.AccessionPrefix?.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(prefix))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Kho chưa cấu hình Ký hiệu ĐKCB. Hãy vào quản lý kho để thiết lập trước."
                });
            }

            var numberLength = Math.Clamp(warehouse.AccessionNumberLength, 4, 12);
            var nextNumber = Math.Max(1L, warehouse.NextAccessionNumber);
            var accessionNumber = prefix + nextNumber.ToString(
                "D" + numberLength,
                CultureInfo.InvariantCulture);

            return Json(new
            {
                success = true,
                accessionNumber
            });
        }

        //  Trang thêm mới sách
        [Authorize(Policy = "Permission:Books.Create")]
        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Authors = _context.Authors
                .AsNoTracking()
                .OrderByDescending(a => a.UpdatedAt ?? a.CreatedAt)
                .ThenBy(a => a.Name)
                .Select(a => new SelectListItem
                {
                    Value = a.Id,
                    Text = a.Name
                })
                .ToList();

            ViewBag.Categories = _context.Categories
                .AsNoTracking()
                .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt)
                .ThenBy(c => c.Name)
                .Select(c => new SelectListItem
                {
                    Value = c.Id,
                    Text = c.Name
                })
                .ToList();

            ViewBag.Publishers = _context.Publishers
                .AsNoTracking()
                .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                .ThenBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id,
                    Text = p.Name
                })
                .ToList();

            ViewBag.Subjects = _context.Subjects
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Name
                })
                .ToList();

            // Chỉ hiển thị kho đang hoạt động khi thêm tài liệu mới.
            ViewBag.Warehouses = _context.Warehouses
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Code + " - " + x.Name
                })
                .ToList();

            return View();
        }

        // ============================================================================
        // THÊM TÀI LIỆU MỚI - POST
        // ============================================================================


        [Authorize(Policy = "Permission:Books.Create")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(600_000_000)]
        [RequestFormLimits(
     ValueLengthLimit = int.MaxValue,
     MultipartBodyLengthLimit = 600_000_000)]
        public async Task<IActionResult> Create(
     Book book,

     // NHIỀU TÁC GIẢ
     List<string>? SelectedAuthorIds,

     // NHIỀU THỂ LOẠI
     List<string>? SelectedCategoryIds,

     // NHIỀU NHÀ XUẤT BẢN
     List<string>? SelectedPublisherIds,

     // NHIỀU CHỦ ĐỀ
     List<string>? SelectedSubjectIds,

     IFormFile? ImageFile,
     IFormFile? BookFile,

     bool HasTextContent = false,
     bool HasPdfContent = false,

     CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();

            _logger.LogInformation(
                "========== BOOK CREATE START ==========");

            const long MAX_PDF_SIZE = 500L * 1024 * 1024;
            const long MAX_COVER_SIZE = 5L * 1024 * 1024;

            try
            {
                // ============================================================
                // 1. KHÔNG CHO CLIENT BIND CÁC FIELD HỆ THỐNG
                // ============================================================

                ModelState.Remove(nameof(Book.Id));
                ModelState.Remove(nameof(Book.RowVersion));
                ModelState.Remove(nameof(Book.Slug));
                ModelState.Remove(nameof(Book.Image));
                ModelState.Remove(nameof(Book.SourceFilePath));
                ModelState.Remove(nameof(Book.SourceFileType));
                ModelState.Remove(nameof(Book.CreatedAt));
                ModelState.Remove(nameof(Book.UpdatedAt));
                ModelState.Remove(nameof(Book.IsDeleted));
                ModelState.Remove(nameof(Book.DeletedAt));
                ModelState.Remove(nameof(Book.Views));
                ModelState.Remove(nameof(Book.CreatedByUserId));
                ModelState.Remove(nameof(Book.CreatedByName));
                // ĐKCB được kiểm tra nghiệp vụ trong transaction; không dùng validation binding mặc định.
                ModelState.Remove(nameof(Book.AccessionNumber));

                // ============================================================
                // 2. NORMALIZE DANH SÁCH ID
                // ============================================================

                var authorIds =
                    (SelectedAuthorIds ?? new List<string>())
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                var categoryIds =
                    (SelectedCategoryIds ?? new List<string>())
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                var publisherIds =
                    (SelectedPublisherIds ?? new List<string>())
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                var subjectIds =
                    (SelectedSubjectIds ?? new List<string>())
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                // ============================================================
                // 3. CHUẨN HÓA CÁC FIELD TEXT
                // ============================================================

                book.Title = book.Title?.Trim() ?? string.Empty;

                book.Isbn = NormalizeText(book.Isbn);

                book.Language =
                    NormalizeText(book.Language) ?? "Tiếng Việt";

                book.PlaceOfPublication = NormalizeText(book.PlaceOfPublication);
                book.SeriesTitle = NormalizeText(book.SeriesTitle);
                book.VolumeNumber = NormalizeText(book.VolumeNumber);
                book.VolumeTitle = NormalizeText(book.VolumeTitle);
                book.OtherTitleInformation = NormalizeText(book.OtherTitleInformation);
                book.ShelfLocation = NormalizeText(book.ShelfLocation);
                book.Edition = NormalizeText(book.Edition);
                book.DeweyCode = NormalizeText(book.DeweyCode);
                book.CallNumber = NormalizeText(book.CallNumber);
                book.CutterNumber = NormalizeText(book.CutterNumber);
                book.AccessionNumber = NormalizeText(book.AccessionNumber);
                book.PhysicalDescription = NormalizeText(book.PhysicalDescription);
                book.DocumentType = NormalizeText(book.DocumentType);


                // ============================================================
                // CHUẨN HÓA VÀ KIỂM TRA KHO
                // ============================================================

                book.WarehouseId = string.IsNullOrWhiteSpace(book.WarehouseId)
                    ? null
                    : book.WarehouseId.Trim();

                if (!string.IsNullOrWhiteSpace(book.WarehouseId))
                {
                    bool warehouseExists = await _context.Warehouses
                        .AsNoTracking()
                        .AnyAsync(
                            x => x.Id == book.WarehouseId && x.IsActive,
                            cancellationToken);

                    if (!warehouseExists)
                    {
                        ModelState.AddModelError(
                            nameof(Book.WarehouseId),
                            "Kho được chọn không tồn tại hoặc đã ngừng hoạt động.");
                    }
                }


                book.Summary = NormalizeText(book.Summary);
                book.Keywords = NormalizeText(book.Keywords);

                // Mô tả hiển thị do BE tự tổng hợp khi trả API.
                book.Description = null;

                // ============================================================
                // 4. VALIDATE TÁC GIẢ / THỂ LOẠI / NXB
                // ============================================================

                if (authorIds.Count == 0)
                {
                    ModelState.AddModelError(
                        "SelectedAuthorIds",
                        "Vui lòng chọn ít nhất một tác giả.");
                }

                if (categoryIds.Count == 0)
                {
                    ModelState.AddModelError(
                        "SelectedCategoryIds",
                        "Vui lòng chọn ít nhất một thể loại.");
                }

                if (publisherIds.Count == 0)
                {
                    ModelState.AddModelError(
                        "SelectedPublisherIds",
                        "Vui lòng chọn ít nhất một nhà xuất bản.");
                }

                // ============================================================
                // 5. VALIDATE TITLE
                // ============================================================

                if (string.IsNullOrWhiteSpace(book.Title))
                {
                    ModelState.AddModelError(
                        nameof(Book.Title),
                        "Tiêu đề tài liệu là bắt buộc.");
                }
                else if (book.Title.Length > 500)
                {
                    ModelState.AddModelError(
                        nameof(Book.Title),
                        "Tiêu đề tài liệu không được vượt quá 500 ký tự.");
                }

                // ============================================================
                // 6. VALIDATE DOCUMENT TYPE
                // ============================================================

                if (string.IsNullOrWhiteSpace(book.DocumentType))
                {
                    ModelState.AddModelError(
                        nameof(Book.DocumentType),
                        "Vui lòng chọn loại tài liệu.");
                }
                else if (book.DocumentType.Length > 50)
                {
                    ModelState.AddModelError(
                        nameof(Book.DocumentType),
                        "Loại tài liệu không được vượt quá 50 ký tự.");
                }

                // ============================================================
                // 7. VALIDATE QUANTITY
                // ============================================================

                if (book.Quantity < 1 || book.Quantity > 1_000_000)
                {
                    ModelState.AddModelError(
                        nameof(Book.Quantity),
                        "Số bản lưu trữ phải từ 1 đến 1.000.000.");
                }

                // ============================================================
                // 8. VALIDATE PUBLISH YEAR
                // ============================================================

                if (book.PublishYear.HasValue &&
                    (book.PublishYear.Value < 1800 ||
                     book.PublishYear.Value > 2100))
                {
                    ModelState.AddModelError(
                        nameof(Book.PublishYear),
                        "Năm xuất bản phải nằm trong khoảng từ 1800 đến 2100.");
                }

                // ============================================================
                // 9. VALIDATE RELEASE DATE
                // ============================================================

                if (book.ReleaseDate.HasValue &&
                    book.ReleaseDate.Value.Date > DateTime.UtcNow.Date)
                {
                    ModelState.AddModelError(
                        nameof(Book.ReleaseDate),
                        "Ngày phát hành không được lớn hơn ngày hiện tại.");
                }

                // ============================================================
                // 10. VALIDATE ISBN
                // ============================================================

                if (!string.IsNullOrWhiteSpace(book.Isbn))
                {
                    if (!IsValidIsbn(book.Isbn))
                    {
                        ModelState.AddModelError(
                            nameof(Book.Isbn),
                            "ISBN không hợp lệ.");
                    }
                }

                // ============================================================
                // 11. VALIDATE CONTENT TYPE
                // ============================================================

                if (!HasTextContent && !HasPdfContent)
                {
                    ModelState.AddModelError(
                        "ContentType",
                        "Vui lòng chọn ít nhất một dạng nội dung: nội dung đọc trực tiếp hoặc file PDF.");
                }

                // ============================================================
                // 12. VALIDATE PDF
                // ============================================================

                if (HasPdfContent)
                {
                    if (BookFile == null || BookFile.Length <= 0)
                    {
                        ModelState.AddModelError(
                            "BookFile",
                            "Bạn đã chọn có file PDF nhưng chưa tải file PDF.");
                    }
                    else
                    {
                        if (BookFile.Length > MAX_PDF_SIZE)
                        {
                            ModelState.AddModelError(
                                "BookFile",
                                "Kích thước file PDF không được vượt quá 500MB.");
                        }

                        var extension =
                            Path.GetExtension(BookFile.FileName)
                                .ToLowerInvariant();

                        if (extension != ".pdf")
                        {
                            ModelState.AddModelError(
                                "BookFile",
                                "Chỉ được phép tải lên file PDF.");
                        }
                        else if (
                            BookFile.Length <= MAX_PDF_SIZE &&
                            !await IsPdfFileAsync(
                                BookFile,
                                cancellationToken))
                        {
                            ModelState.AddModelError(
                                "BookFile",
                                "File không phải PDF hợp lệ.");
                        }
                    }
                }
                else
                {
                    BookFile = null;
                }

                // ============================================================
                // 13. VALIDATE ẢNH BÌA
                // ============================================================

                if (ImageFile != null &&
                    ImageFile.Length > 0)
                {
                    if (ImageFile.Length > MAX_COVER_SIZE)
                    {
                        ModelState.AddModelError(
                            "ImageFile",
                            "Ảnh bìa không được vượt quá 5MB.");
                    }

                    if (!IsSupportedImageExtension(ImageFile.FileName))
                    {
                        ModelState.AddModelError(
                            "ImageFile",
                            "Ảnh bìa chỉ hỗ trợ JPG, JPEG, PNG hoặc WEBP.");
                    }
                    else if (
                        ImageFile.Length <= MAX_COVER_SIZE &&
                        !await IsSupportedImageFileAsync(
                            ImageFile,
                            cancellationToken))
                    {
                        ModelState.AddModelError(
                            "ImageFile",
                            "File ảnh bìa không hợp lệ.");
                    }
                }

                // ============================================================
                // 14. VALIDATE AUTHORS TỪ DATABASE
                // ============================================================

                var validAuthorIds =
                    await _context.Authors
                        .AsNoTracking()
                        .Where(x => authorIds.Contains(x.Id))
                        .Select(x => x.Id)
                        .ToListAsync(cancellationToken);

                if (validAuthorIds.Count != authorIds.Count)
                {
                    ModelState.AddModelError(
                        "SelectedAuthorIds",
                        "Một hoặc nhiều tác giả không tồn tại.");
                }

                // ============================================================
                // 15. VALIDATE CATEGORIES TỪ DATABASE
                // ============================================================

                var validCategoryIds =
                    await _context.Categories
                        .AsNoTracking()
                        .Where(x => categoryIds.Contains(x.Id))
                        .Select(x => x.Id)
                        .ToListAsync(cancellationToken);

                if (validCategoryIds.Count != categoryIds.Count)
                {
                    ModelState.AddModelError(
                        "SelectedCategoryIds",
                        "Một hoặc nhiều thể loại không tồn tại.");
                }

                // ============================================================
                // 16. VALIDATE PUBLISHERS TỪ DATABASE
                // ============================================================

                var validPublisherIds =
                    await _context.Publishers
                        .AsNoTracking()
                        .Where(x => publisherIds.Contains(x.Id))
                        .Select(x => x.Id)
                        .ToListAsync(cancellationToken);

                if (validPublisherIds.Count != publisherIds.Count)
                {
                    ModelState.AddModelError(
                        "SelectedPublisherIds",
                        "Một hoặc nhiều nhà xuất bản không tồn tại.");
                }

                // ============================================================
                // 17. VALIDATE SUBJECTS TỪ DATABASE
                // ============================================================

                List<string> validSubjectIds = new();

                if (subjectIds.Count > 0)
                {
                    validSubjectIds =
                        await _context.Subjects
                            .AsNoTracking()
                            .Where(x =>
                                !x.IsDeleted &&
                                subjectIds.Contains(x.Id))
                            .Select(x => x.Id)
                            .ToListAsync(cancellationToken);

                    if (validSubjectIds.Count != subjectIds.Count)
                    {
                        ModelState.AddModelError(
                            "SelectedSubjectIds",
                            "Một hoặc nhiều chủ đề không hợp lệ.");
                    }
                }

                // ============================================================
                // 18. GÁN LEGACY ID
                // ============================================================

                book.AuthorId = validAuthorIds.FirstOrDefault();
                book.CategoryId = validCategoryIds.FirstOrDefault();
                book.PublisherId = validPublisherIds.FirstOrDefault();

                // ============================================================
                // 19. XÓA MODELSTATE ERROR CŨ CỦA 3 FIELD LEGACY
                // ============================================================

                ModelState.Remove(nameof(Book.AuthorId));
                ModelState.Remove(nameof(Book.CategoryId));
                ModelState.Remove(nameof(Book.PublisherId));

                // ============================================================

                // GIỚI HẠN SỐ NGƯỜI ĐỌC ĐỒNG THỜI
                // Không sử dụng Quantity vì Quantity là số bản sách vật lý.
                // ============================================================

                if (book.MaxConcurrentReaders.HasValue &&
                    (book.MaxConcurrentReaders.Value < 1 ||
                     book.MaxConcurrentReaders.Value > 100_000))
                {
                    ModelState.AddModelError(
                        nameof(Book.MaxConcurrentReaders),
                        "Số người đọc đồng thời phải từ 1 đến 100.000.");
                }

                if (book.IsConcurrentReadLimitEnabled &&
                    !book.MaxConcurrentReaders.HasValue)
                {
                    ModelState.AddModelError(
                        nameof(Book.MaxConcurrentReaders),
                        "Vui lòng nhập số người đọc tối đa khi bật giới hạn.");
                }

                if (book.ReadingDurationDays.HasValue &&
                    (book.ReadingDurationDays.Value < 1 ||
                     book.ReadingDurationDays.Value > 365))
                {
                    ModelState.AddModelError(
                        nameof(Book.ReadingDurationDays),
                        "Thời hạn giữ lượt đọc phải từ 1 đến 365 ngày.");
                }

                if (book.IsConcurrentReadLimitEnabled &&
                    !book.ReadingDurationDays.HasValue)
                {
                    ModelState.AddModelError(
                        nameof(Book.ReadingDurationDays),
                        "Vui lòng nhập thời hạn giữ lượt đọc khi bật giới hạn.");
                }

                // ============================================================
                // GIỚI HẠN SỐ TRANG ĐỌC
                // ============================================================

                if (!book.IsPageLimitEnabled)
                {
                    book.MaxReadablePages = null;
                    ModelState.Remove(nameof(Book.MaxReadablePages));
                }
                else if (!book.MaxReadablePages.HasValue ||
                         book.MaxReadablePages.Value < 1 ||
                         book.MaxReadablePages.Value > 1_000_000)
                {
                    ModelState.AddModelError(
                        nameof(Book.MaxReadablePages),
                        "Khi bật giới hạn, số trang tối đa phải từ 1 đến 1.000.000.");
                }

                // ============================================================
                // 21. MODEL VALIDATION
                // ============================================================

                if (!ModelState.IsValid)
                {
                    var errors =
                        ModelState
                            .Where(x => x.Value?.Errors.Count > 0)
                            .ToDictionary(
                                x => x.Key,
                                x => x.Value!
                                    .Errors
                                    .Select(e =>
                                        string.IsNullOrWhiteSpace(e.ErrorMessage)
                                            ? "Giá trị không hợp lệ."
                                            : e.ErrorMessage)
                                    .ToArray());

                    _logger.LogWarning(
                        "BOOK CREATE VALIDATION FAILED. ErrorCount={ErrorCount}",
                        errors.Count);

                    return BadRequest(new
                    {
                        success = false,
                        errors
                    });
                }

                // ============================================================
                // 22. TRANSACTION
                // ============================================================

                string? bookStorageFolder = null;
                string? coverFilePath = null;

                bool committed = false;
                bool hasPages = false;

                await using var transaction =
                    await _context.Database
                        .BeginTransactionAsync(
                            System.Data.IsolationLevel.Serializable,
                            cancellationToken);

                try
                {
                    // ========================================================
                    // CẤP / KIỂM TRA SỐ ĐĂNG KÝ CÁ BIỆT THEO KHO
                    // - Có nhập: giữ số nhân viên nhập nếu chưa tồn tại.
                    // - Để trống: tự cấp số tiếp theo.
                    // - Không chọn kho: không cấp số ĐKCB.
                    // - Bộ đếm chỉ tăng, tuyệt đối không giảm hoặc tái sử dụng.
                    // ========================================================

                    if (!string.IsNullOrWhiteSpace(book.WarehouseId))
                    {
                        var warehouseForAccession = await _context.Warehouses
                            .FirstOrDefaultAsync(
                                x => x.Id == book.WarehouseId && x.IsActive,
                                cancellationToken);

                        if (warehouseForAccession == null)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            return BadRequest(new
                            {
                                success = false,
                                errors = new Dictionary<string, string[]>
                                {
                                    [nameof(Book.WarehouseId)] =
                                        new[] { "Kho được chọn không tồn tại hoặc đã ngừng hoạt động." }
                                }
                            });
                        }

                        var accessionPrefix =
                            warehouseForAccession.AccessionPrefix?
                                .Trim()
                                .ToUpperInvariant();

                        if (string.IsNullOrWhiteSpace(accessionPrefix))
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            return BadRequest(new
                            {
                                success = false,
                                errors = new Dictionary<string, string[]>
                                {
                                    [nameof(Book.AccessionNumber)] =
                                        new[] { "Kho chưa cấu hình ký hiệu ĐKCB. Vui lòng cấu hình kho trước khi thêm tài liệu." }
                                }
                            });
                        }

                        int accessionLength =
                            Math.Clamp(warehouseForAccession.AccessionNumberLength, 4, 12);

                        long currentNextNumber =
                            Math.Max(1L, warehouseForAccession.NextAccessionNumber);

                        // Mã nhập tay được chuẩn hóa chữ hoa; nếu bỏ trống thì tự sinh.
                        string? requestedAccessionNumber =
                            NormalizeText(book.AccessionNumber)?.ToUpperInvariant();

                        bool isManualAccession =
                            !string.IsNullOrWhiteSpace(requestedAccessionNumber);

                        string finalAccessionNumber;

                        if (isManualAccession)
                        {
                            finalAccessionNumber = requestedAccessionNumber!;
                        }
                        else
                        {
                            finalAccessionNumber =
                                accessionPrefix +
                                currentNextNumber.ToString(
                                    "D" + accessionLength,
                                    CultureInfo.InvariantCulture);
                        }

                        if (finalAccessionNumber.Length > 50)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            return BadRequest(new
                            {
                                success = false,
                                errors = new Dictionary<string, string[]>
                                {
                                    [nameof(Book.AccessionNumber)] =
                                        new[] { "Số đăng ký cá biệt không được vượt quá 50 ký tự." }
                                }
                            });
                        }

                        // Kiểm tra trùng trên toàn bộ bảng Books, bao gồm cả tài liệu đã xóa mềm.
                        // Không lọc IsDeleted để số đã cấp không bị tái sử dụng.
                        bool accessionAlreadyExists = await _context.Books
                            .AsNoTracking()
                            .AnyAsync(
                                x => x.AccessionNumber != null &&
                                     x.AccessionNumber.ToUpper() ==
                                     finalAccessionNumber.ToUpper(),
                                cancellationToken);

                        if (accessionAlreadyExists)
                        {
                            await transaction.RollbackAsync(cancellationToken);
                            return Conflict(new
                            {
                                success = false,
                                errors = new Dictionary<string, string[]>
                                {
                                    [nameof(Book.AccessionNumber)] =
                                        new[]
                                        {
                                            $"Số đăng ký cá biệt '{finalAccessionNumber}' đã được cấp. Vui lòng nhập số khác."
                                        }
                                },
                                message = "Số đăng ký cá biệt đã tồn tại."
                            });
                        }

                        book.AccessionNumber = finalAccessionNumber;

                        // Chỉ đồng bộ bộ đếm khi mã nhập tay đúng tiền tố kho
                        // và phần hậu tố là số. Không bao giờ giảm bộ đếm.
                        if (finalAccessionNumber.StartsWith(
                                accessionPrefix,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            string numericPart =
                                finalAccessionNumber.Substring(accessionPrefix.Length);

                            if (long.TryParse(
                                    numericPart,
                                    NumberStyles.None,
                                    CultureInfo.InvariantCulture,
                                    out long usedNumber) &&
                                usedNumber >= currentNextNumber)
                            {
                                if (usedNumber == long.MaxValue)
                                {
                                    await transaction.RollbackAsync(cancellationToken);
                                    return BadRequest(new
                                    {
                                        success = false,
                                        errors = new Dictionary<string, string[]>
                                        {
                                            [nameof(Book.AccessionNumber)] =
                                                new[] { "Số đăng ký cá biệt vượt giới hạn bộ đếm của kho." }
                                        }
                                    });
                                }

                                warehouseForAccession.NextAccessionNumber =
                                    usedNumber + 1;
                            }
                        }

                        // Với mã tự sinh, tăng bộ đếm ngay sau khi đã xác định mã.
                        if (!isManualAccession)
                        {
                            if (currentNextNumber == long.MaxValue)
                            {
                                await transaction.RollbackAsync(cancellationToken);
                                return BadRequest(new
                                {
                                    success = false,
                                    errors = new Dictionary<string, string[]>
                                    {
                                        [nameof(Book.AccessionNumber)] =
                                            new[] { "Bộ đếm số đăng ký của kho đã đạt giới hạn." }
                                    }
                                });
                            }

                            warehouseForAccession.NextAccessionNumber =
                                Math.Max(
                                    warehouseForAccession.NextAccessionNumber,
                                    currentNextNumber + 1);
                        }

                        warehouseForAccession.UpdatedAt = DateTime.UtcNow;
                    }
                    else
                    {
                        // Không phân kho thì không cấp số ĐKCB tại bước tạo mới.
                        // Không cho client gửi một mã rời không gắn với kho.
                        book.AccessionNumber = null;
                    }

                    // ========================================================
                    // 22.1 BOOK SYSTEM DATA
                    // ========================================================

                    book.Id = Guid.NewGuid().ToString();

                    book.CreatedAt = DateTime.UtcNow;
                    book.UpdatedAt = DateTime.UtcNow;

                    // Ghi nhận nhân sự tạo tài liệu từ phiên đăng nhập.
                    // Không lấy CreatedByUserId / CreatedByName từ dữ liệu gửi lên.
                    book.CreatedByUserId =
                        User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

                    book.CreatedByName =
                        User.FindFirst("FullName")?.Value
                        ?? User.Identity?.Name
                        ?? "Không xác định";

                    book.IsDeleted = false;
                    book.DeletedAt = null;

                    book.Type = "ebook";

                    book.SourceFileType =
                        HasPdfContent
                            ? "pdf"
                            : null;

                    // ========================================================
                    // 22.2 SLUG
                    // ========================================================

                    book.Slug = GenerateUniqueSlug(book.Title);

                    // ========================================================
                    // 22.3 ẢNH BÌA
                    // ========================================================

                    if (ImageFile != null &&
                        ImageFile.Length > 0)
                    {
                        var uploadDirectory =
                            Path.Combine(
                                _env.WebRootPath,
                                "uploads",
                                "books");

                        Directory.CreateDirectory(uploadDirectory);

                        var extension =
                            Path.GetExtension(ImageFile.FileName)
                                .ToLowerInvariant();

                        var fileName =
                            $"{Guid.NewGuid():N}{extension}";

                        coverFilePath =
                            Path.Combine(uploadDirectory, fileName);

                        await using (
                            var coverStream =
                                new FileStream(
                                    coverFilePath,
                                    FileMode.CreateNew,
                                    FileAccess.Write,
                                    FileShare.None,
                                    64 * 1024,
                                    useAsync: true))
                        {
                            await ImageFile.CopyToAsync(
                                coverStream,
                                cancellationToken);

                            await coverStream.FlushAsync(
                                cancellationToken);
                        }

                        book.Image = $"/uploads/books/{fileName}";
                    }

                    // ========================================================
                    // 22.4 LƯU BOOK
                    // ========================================================

                    _context.Books.Add(book);

                    await _context.SaveChangesAsync(cancellationToken);

                    // ========================================================
                    // 22.4.1. TỰ ĐỘNG TẠO SLOT ĐỌC ĐỒNG THỜI
                    // ========================================================

                    if (book.IsConcurrentReadLimitEnabled)
                    {
                        await SyncBookReadingSlotsAsync(
                            book.Id,
                            book.MaxConcurrentReaders!.Value,
                            cancellationToken);
                    }

                    // ========================================================
                    // 22.5 BOOK AUTHORS
                    // ========================================================

                    _context.BookAuthors.AddRange(
                        validAuthorIds.Select(
                            authorId =>
                                new BookAuthor
                                {
                                    BookId = book.Id,
                                    AuthorId = authorId
                                }));

                    // ========================================================
                    // 22.6 BOOK CATEGORIES
                    // ========================================================

                    _context.BookCategories.AddRange(
                        validCategoryIds.Select(
                            categoryId =>
                                new BookCategory
                                {
                                    BookId = book.Id,
                                    CategoryId = categoryId
                                }));

                    // ========================================================
                    // 22.7 BOOK PUBLISHERS
                    // ========================================================

                    _context.BookPublishers.AddRange(
                        validPublisherIds.Select(
                            publisherId =>
                                new BookPublisher
                                {
                                    BookId = book.Id,
                                    PublisherId = publisherId
                                }));

                    // ========================================================
                    // 22.8 BOOK SUBJECTS
                    // ========================================================

                    if (validSubjectIds.Count > 0)
                    {
                        _context.BookSubjects.AddRange(
                            validSubjectIds.Select(
                                subjectId =>
                                    new BookSubject
                                    {
                                        BookId = book.Id,
                                        SubjectId = subjectId
                                    }));
                    }

                    // ========================================================
                    // 22.9 SAVE RELATIONS
                    // ========================================================

                    await _context.SaveChangesAsync(cancellationToken);

                    // ========================================================
                    // 22.10 LƯU PDF (NẰM NGOÀI WWWROOT)
                    // ========================================================

                    if (HasPdfContent &&
                        BookFile != null &&
                        BookFile.Length > 0)
                    {
                        bookStorageFolder =
                            Path.Combine(
                                _env.ContentRootPath,
                                "Storage",
                                "Books",
                                book.Id);

                        Directory.CreateDirectory(bookStorageFolder);

                        var finalPdfPath =
                            Path.Combine(
                                bookStorageFolder,
                                "original.pdf");

                        var tempPdfPath =
                            Path.Combine(
                                bookStorageFolder,
                                $".upload-{Guid.NewGuid():N}.tmp");

                        try
                        {
                            await using (
                                var pdfStream =
                                    new FileStream(
                                        tempPdfPath,
                                        FileMode.CreateNew,
                                        FileAccess.Write,
                                        FileShare.None,
                                        1024 * 1024,
                                        useAsync: true))
                            {
                                await BookFile.CopyToAsync(
                                    pdfStream,
                                    cancellationToken);

                                await pdfStream.FlushAsync(
                                    cancellationToken);
                            }

                            System.IO.File.Move(
                                tempPdfPath,
                                finalPdfPath);
                        }
                        catch
                        {
                            TryDeleteFile(tempPdfPath);
                            throw;
                        }

                        book.SourceFilePath =
                            Path.Combine(
                                "Storage",
                                "Books",
                                book.Id,
                                "original.pdf")
                            .Replace("\\", "/");

                        book.SourceFileType = "pdf";

                        await _context.SaveChangesAsync(cancellationToken);

                        _logger.LogInformation(
                            "BOOK CREATE: PDF saved. BookId={BookId}",
                            book.Id);
                    }

                    // ========================================================
                    // 22.11 LƯU PAGES TEXT
                    // ========================================================

                    if (HasTextContent &&
                        book.BookPages?.Any() == true)
                    {
                        int pageNumber = 1;

                        foreach (var item in book.BookPages)
                        {
                            if (string.IsNullOrWhiteSpace(item.Content))
                            {
                                continue;
                            }

                            _context.Pages.Add(
                                new Page
                                {
                                    Id = Guid.NewGuid().ToString(),
                                    BookId = book.Id,
                                    PageNumber = pageNumber++,
                                    Content = item.Content.Trim(),
                                    CreatedAt = DateTime.UtcNow
                                });
                        }

                        await _context.SaveChangesAsync(cancellationToken);
                    }

                    // ========================================================
                    // 22.12 REGENERATE MARC21
                    // ========================================================

                    await _marc21Service.RegenerateAsync(book.Id);

                    await _context.SaveChangesAsync(cancellationToken);

                    // ========================================================
                    // 22.13 KIỂM TRA PAGES TRƯỚC KHI COMMIT
                    // ========================================================

                    hasPages =
                        HasTextContent &&
                        await _context.Pages
                            .AsNoTracking()
                            .AnyAsync(
                                x => x.BookId == book.Id,
                                cancellationToken);

                    // ========================================================
                    // 22.14 COMMIT
                    // ========================================================

                    await transaction.CommitAsync(cancellationToken);

                    // Chỉ đánh dấu sau khi CommitAsync hoàn tất.
                    committed = true;
                }
                catch (OperationCanceledException)
                    when (cancellationToken.IsCancellationRequested)
                {
                    if (!committed)
                    {
                        try
                        {
                            await transaction.RollbackAsync(
                                CancellationToken.None);
                        }
                        catch (Exception rollbackEx)
                        {
                            _logger.LogError(
                                rollbackEx,
                                "BOOK CREATE ROLLBACK FAILED. BookId={BookId}",
                                book.Id);
                        }

                        TryDeleteDirectory(bookStorageFolder);
                        TryDeleteFile(coverFilePath);
                    }

                    _logger.LogWarning(
                        "BOOK CREATE CANCELLED. BookId={BookId}, Committed={Committed}",
                        book.Id,
                        committed);

                    if (committed)
                    {
                        // Dữ liệu đã Commit: không được xóa file hoặc Rollback.
                        return Json(new
                        {
                            success = true,
                            bookId = book.Id,
                            hasTextContent = HasTextContent,
                            hasPdfContent = HasPdfContent,
                            hasPages,
                            message = "Đã thêm tài liệu thành công."
                        });
                    }

                    return StatusCode(
                        499,
                        new
                        {
                            success = false,
                            message = "Thao tác tải tài liệu đã bị hủy."
                        });
                }
                catch (Exception ex)
                {
                    if (!committed)
                    {
                        try
                        {
                            await transaction.RollbackAsync(
                                CancellationToken.None);
                        }
                        catch (Exception rollbackEx)
                        {
                            _logger.LogError(
                                rollbackEx,
                                "BOOK CREATE ROLLBACK FAILED. BookId={BookId}",
                                book.Id);
                        }

                        TryDeleteDirectory(bookStorageFolder);
                        TryDeleteFile(coverFilePath);
                    }

                    _logger.LogError(
                        ex,
                        "BOOK CREATE FAILED. BookId={BookId}, Committed={Committed}",
                        book.Id,
                        committed);

                    if (committed)
                    {
                        // Không báo thất bại khi dữ liệu đã được lưu thành công.
                        return Json(new
                        {
                            success = true,
                            bookId = book.Id,
                            hasTextContent = HasTextContent,
                            hasPdfContent = HasPdfContent,
                            hasPages,
                            message = "Đã thêm tài liệu thành công."
                        });
                    }

                    return StatusCode(
                        StatusCodes.Status500InternalServerError,
                        new
                        {
                            success = false,
                            message = "Không thể thêm tài liệu. Vui lòng thử lại."
                        });
                }

                // ============================================================
                // 23. ACTIVITY LOG - SAU KHI COMMIT
                // ============================================================

                await LogBookActivityAsync(
                    action: "Create",
                    description: $"Thêm tài liệu mới: {book.Title}",
                    book: book,
                    newValues: new
                    {
                        book.Title,
                        book.Language,
                        book.Isbn,
                        book.PublishYear,
                        book.DocumentType,
                        book.Quantity,
                        book.AccessionNumber,
                        book.PlaceOfPublication,
                        book.SeriesTitle,
                        book.VolumeNumber,
                        book.VolumeTitle,
                        book.OtherTitleInformation,
                        book.ShelfLocation,
                        book.Edition,
                        book.DeweyCode,
                        book.CallNumber,
                        book.CutterNumber,
                        book.PhysicalDescription,
                        book.Summary,
                        book.Keywords,
                        book.WarehouseId,
                        book.CreatedByUserId,
                        book.CreatedByName,

                        AuthorIds = validAuthorIds,
                        CategoryIds = validCategoryIds,
                        PublisherIds = validPublisherIds,
                        SubjectIds = validSubjectIds,

                        HasTextContent,
                        HasPdfContent,
                        HasImage = !string.IsNullOrWhiteSpace(book.Image),

                        book.IsPageLimitEnabled,
                        book.MaxReadablePages,
                        book.IsConcurrentReadLimitEnabled,
                        book.MaxConcurrentReaders,
                        book.ReadingDurationDays
                    });

                // ============================================================
                // 24. LOG THÀNH CÔNG
                // ============================================================

                stopwatch.Stop();

                _logger.LogInformation(
                    "BOOK CREATE SUCCESS. " +
                    "BookId={BookId}, " +
                    "Authors={Authors}, " +
                    "Categories={Categories}, " +
                    "Publishers={Publishers}, " +
                    "Subjects={Subjects}, " +
                    "HasText={HasText}, " +
                    "HasPdf={HasPdf}, " +
                    "HasPages={HasPages}, " +
                    "Time={Time}ms",

                    book.Id,
                    validAuthorIds.Count,
                    validCategoryIds.Count,
                    validPublisherIds.Count,
                    validSubjectIds.Count,
                    HasTextContent,
                    HasPdfContent,
                    hasPages,
                    stopwatch.ElapsedMilliseconds);

                // ============================================================
                // 25. RESPONSE
                // ============================================================

                string message;

                if (HasTextContent && HasPdfContent)
                {
                    message =
                        "Đã thêm tài liệu gồm nội dung đọc trực tiếp và file PDF.";
                }
                else if (HasTextContent)
                {
                    message =
                        "Đã thêm tài liệu. Tiếp tục nhập nội dung từng trang.";
                }
                else
                {
                    message =
                        "Đã thêm tài liệu PDF thành công.";
                }

                return Json(new
                {
                    success = true,
                    bookId = book.Id,
                    hasTextContent = HasTextContent,
                    hasPdfContent = HasPdfContent,
                    hasPages = hasPages,
                    message
                });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(
                    "BOOK CREATE CANCELLED BEFORE TRANSACTION.");

                return StatusCode(
                    499,
                    new
                    {
                        success = false,
                        message = "Thao tác tải tài liệu đã bị hủy."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "BOOK CREATE PRE-TRANSACTION FAILED.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message = "Không thể thêm tài liệu. Vui lòng thử lại."
                    });
            }
        }


        private async Task SyncBookReadingSlotsAsync(
    string bookId,
    int targetSlotCount,
    CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(bookId))
                throw new ArgumentException("BookId không hợp lệ.", nameof(bookId));

            if (targetSlotCount < 1 || targetSlotCount > 100_000)
                throw new InvalidOperationException(
                    "Số slot đọc đồng thời phải từ 1 đến 100.000.");

            var slots = await _context.BookReadingSlots
                .Where(x => x.BookId == bookId)
                .OrderBy(x => x.Id)
                .ToListAsync(cancellationToken);

            var occupiedSlots = slots
                .Where(x => x.IsOccupied)
                .ToList();

            if (occupiedSlots.Count > targetSlotCount)
            {
                throw new InvalidOperationException(
                    $"Hiện có {occupiedSlots.Count} lượt đọc đang sử dụng. " +
                    $"Không thể giảm số người đọc tối đa xuống {targetSlotCount}.");
            }

            // Chỉ xóa slot trống nếu số lượng đang vượt cấu hình.
            var freeSlots = slots
                .Where(x => !x.IsOccupied)
                .OrderByDescending(x => x.Id)
                .ToList();

            int currentCount = slots.Count;

            if (currentCount > targetSlotCount)
            {
                int removeCount = currentCount - targetSlotCount;

                var slotsToRemove = freeSlots
                    .Take(removeCount)
                    .ToList();

                if (slotsToRemove.Count < removeCount)
                {
                    throw new InvalidOperationException(
                        "Không đủ slot trống để điều chỉnh cấu hình.");
                }

                _context.BookReadingSlots.RemoveRange(slotsToRemove);
            }
            else if (currentCount < targetSlotCount)
            {
                int createCount = targetSlotCount - currentCount;

                var newSlots = new List<BookReadingSlot>();

                for (int i = 0; i < createCount; i++)
                {
                    newSlots.Add(new BookReadingSlot
                    {
                        Code = $"SL-{Guid.NewGuid():N}",
                        BookId = bookId,
                        IsOccupied = false,
                        UserId = null,
                        UserBookReadId = null,
                        AssignedAt = null,
                        ReleasedAt = null,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                await _context.BookReadingSlots.AddRangeAsync(
                    newSlots,
                    cancellationToken);
            }

            await _context.SaveChangesAsync(cancellationToken);
        }

        private static string? NormalizeText(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim();
        }


        private static bool IsValidIsbn(string isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn))
                return false;

            // Chuẩn hóa dữ liệu nhập:
            // ISBN-978-604-112345-6
            // ISBN 978-604-112345-6
            // 978-604-112345-6
            // 9786041123456
            // => 9786041123456

            var normalized = isbn
                .Trim()
                .ToUpperInvariant();

            // Bỏ tiền tố ISBN
            if (normalized.StartsWith("ISBN"))
            {
                normalized = normalized.Substring(4)
                    .Trim()
                    .TrimStart('-', ':');
            }

            // Bỏ khoảng trắng, dấu -, dấu chấm
            normalized = Regex.Replace(
                normalized,
                @"[\s\-.]",
                "");

            // ============================================================
            // ISBN-10
            // 9 chữ số + chữ số cuối hoặc X
            // Không kiểm tra checksum
            // ============================================================

            if (Regex.IsMatch(
                normalized,
                @"^\d{9}[\dX]$"))
            {
                return true;
            }

            // ============================================================
            // ISBN-13
            // Đúng 13 chữ số
            // Không kiểm tra checksum
            // ============================================================

            if (Regex.IsMatch(
                normalized,
                @"^\d{13}$"))
            {
                return true;
            }

            return false;
        }

        private static string? NormalizeIsbn(string? isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn))
                return null;

            var normalized = isbn
                .Trim()
                .ToUpperInvariant();

            // Bỏ tiền tố ISBN
            if (normalized.StartsWith("ISBN"))
            {
                normalized = normalized.Substring(4)
                    .Trim()
                    .TrimStart('-', ':');
            }

            // Bỏ khoảng trắng, dấu -, dấu chấm
            normalized = Regex.Replace(
                normalized,
                @"[\s\-.]",
                "");

            return string.IsNullOrWhiteSpace(normalized)
                ? null
                : normalized;
        }

        // Tạo slug duy nhất
        private string GenerateUniqueSlug(string title)
        {
            string baseSlug = GenerateSlug(title);
            string slug = baseSlug;
            int count = 1;

            while (_context.Books.Any(b => b.Slug == slug))
            {
                slug = $"{baseSlug}-{count}";
                count++;
            }

            return slug;
        }

        // ============================================================
        // KIỂM TRA PDF MAGIC BYTES
        // ============================================================

        private static async Task<bool> IsPdfFileAsync(
            IFormFile file,
            CancellationToken cancellationToken = default)
        {
            if (file.Length < 5)
                return false;

            await using var stream =
                file.OpenReadStream();

            byte[] header = new byte[5];

            int bytesRead =
                await stream.ReadAsync(
                    header.AsMemory(0, 5),
                    cancellationToken);

            return bytesRead == 5 &&
                   header[0] == (byte)'%' &&
                   header[1] == (byte)'P' &&
                   header[2] == (byte)'D' &&
                   header[3] == (byte)'F' &&
                   header[4] == (byte)'-';
        }


        // ============================================================
        // KIỂM TRA EXTENSION ẢNH
        // ============================================================

        private static bool IsSupportedImageExtension(
            string fileName)
        {
            string extension =
                Path.GetExtension(fileName)
                    .ToLowerInvariant();

            return extension is
                ".jpg" or
                ".jpeg" or
                ".png" or
                ".webp";
        }


        // ============================================================
        // KIỂM TRA MAGIC BYTES ẢNH
        // ============================================================

        private static async Task<bool> IsSupportedImageFileAsync(
            IFormFile file,
            CancellationToken cancellationToken = default)
        {
            if (file.Length < 12)
                return false;

            await using var stream =
                file.OpenReadStream();

            byte[] header = new byte[12];

            int bytesRead =
                await stream.ReadAsync(
                    header.AsMemory(0, 12),
                    cancellationToken);

            if (bytesRead < 12)
                return false;

            // JPEG: FF D8 FF
            bool jpeg =
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF;

            // PNG: 89 50 4E 47 0D 0A 1A 0A
            bool png =
                header[0] == 0x89 &&
                header[1] == 0x50 &&
                header[2] == 0x4E &&
                header[3] == 0x47 &&
                header[4] == 0x0D &&
                header[5] == 0x0A &&
                header[6] == 0x1A &&
                header[7] == 0x0A;

            // WEBP:
            // RIFF .... WEBP
            bool webp =
                header[0] == (byte)'R' &&
                header[1] == (byte)'I' &&
                header[2] == (byte)'F' &&
                header[3] == (byte)'F' &&
                header[8] == (byte)'W' &&
                header[9] == (byte)'E' &&
                header[10] == (byte)'B' &&
                header[11] == (byte)'P';

            return jpeg || png || webp;
        }


        // ============================================================
        // XÓA FILE AN TOÀN
        // ============================================================

        private static void TryDeleteFile(
            string? filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;

            try
            {
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }
            catch
            {
                // Không che exception chính
            }
        }


        // ============================================================
        // XÓA DIRECTORY AN TOÀN
        // ============================================================

        private static void TryDeleteDirectory(
            string? directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                return;

            try
            {
                if (Directory.Exists(directoryPath))
                {
                    Directory.Delete(
                        directoryPath,
                        recursive: true);
                }
            }
            catch
            {
                // Không che exception chính
            }
        }

        // Xử lý slug từ tiêu đề
        private string GenerateSlug(string title)
        {
            string slug = title.ToLowerInvariant();
            slug = slug.Replace("đ", "d");
            slug = Regex.Replace(slug.Normalize(NormalizationForm.FormD), @"\p{IsCombiningDiacriticalMarks}+", "");
            slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
            slug = Regex.Replace(slug, @"\s+", "-").Trim('-');
            return slug;
        }

        // ============================================================
        // XEM CHI TIẾT SÁCH - PRODUCTION
        // ============================================================

        // ============================================================
        // XEM CHI TIẾT SÁCH - PRODUCTION
        // ============================================================
        [Authorize(Policy = "Permission:Books.View")]
        [HttpGet]
        public async Task<IActionResult> Details(
            string id,
            CancellationToken cancellationToken = default)
        {
            // ============================================================
            // 1. VALIDATE ID
            // ============================================================

            if (string.IsNullOrWhiteSpace(id))
            {
                return NotFound();
            }

            try
            {
                // ========================================================
                // 2. LOAD BOOK + CÁC QUAN HỆ CẦN THIẾT
                // ========================================================
                //
                // AsSplitQuery():
                // Tránh Cartesian Explosion khi Book có nhiều collection.
                //
                // ========================================================

                var book = await _context.Books
                    .AsNoTracking()
                    .AsSplitQuery()

                    // LEGACY RELATIONS
                    .Include(b => b.Author)
                    .Include(b => b.Category)
                    .Include(b => b.Publisher)

                    // KHO LƯU TRỮ
                    .Include(b => b.Warehouse)

                    // NHIỀU TÁC GIẢ
                    .Include(b => b.BookAuthors)
                        .ThenInclude(x => x.Author)

                    // NHIỀU THỂ LOẠI
                    .Include(b => b.BookCategories)
                        .ThenInclude(x => x.Category)

                    // NHIỀU NHÀ XUẤT BẢN
                    .Include(b => b.BookPublishers)
                        .ThenInclude(x => x.Publisher)

                    // PAGES
                    .Include(b => b.Pages)

                    // SUBJECT
                    .Include(b => b.BookSubjects)
                        .ThenInclude(x => x.Subject)

                    // MARC21 RECORDS
                    // Subfields được tải riêng bên dưới.
                    .Include(b => b.MarcRecords)

                    .FirstOrDefaultAsync(
                        b => b.Id == id && !b.IsDeleted,
                        cancellationToken);

                // ========================================================
                // 3. BOOK KHÔNG TỒN TẠI
                // ========================================================

                if (book == null)
                {
                    return NotFound();
                }

                // ========================================================
                // 4. LOAD MARC SUBFIELDS
                // ========================================================

                var marcRecordIds = book.MarcRecords?
                    .Select(x => x.Id)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct()
                    .ToList()
                    ?? new List<string>();

                if (marcRecordIds.Count > 0)
                {
                    var marcSubfields = await _context.MarcSubfields
                        .AsNoTracking()
                        .Where(x => marcRecordIds.Contains(x.MarcRecordId))
                        .OrderBy(x => x.MarcRecordId)
                        .ThenBy(x => x.SortOrder)
                        .ToListAsync(cancellationToken);

                    var subfieldsByRecordId = marcSubfields
                        .GroupBy(x => x.MarcRecordId)
                        .ToDictionary(
                            g => g.Key,
                            g => g.ToList());

                    foreach (var record in book.MarcRecords)
                    {
                        record.Subfields.Clear();

                        if (subfieldsByRecordId.TryGetValue(
                            record.Id,
                            out var subfields))
                        {
                            foreach (var subfield in subfields)
                            {
                                record.Subfields.Add(subfield);
                            }
                        }
                    }
                }

                // ========================================================
                // 5. SẮP XẾP MARC RECORD
                // ========================================================

                if (book.MarcRecords != null)
                {
                    book.MarcRecords = book.MarcRecords
                        .OrderBy(x => x.SortOrder)
                        .ThenBy(x => x.Tag)
                        .ToList();
                }

                // ========================================================
                // 6. SẮP XẾP SUBFIELD
                // ========================================================

                if (book.MarcRecords != null)
                {
                    foreach (var record in book.MarcRecords)
                    {
                        if (record.Subfields != null)
                        {
                            record.Subfields = record.Subfields
                                .OrderBy(x => x.SortOrder)
                                .ToList();
                        }
                    }
                }

                // ========================================================
                // 7. TRẠNG THÁI NỘI DUNG TEXT
                // ========================================================

                ViewBag.HasTextContent =
                    book.Pages != null &&
                    book.Pages.Any();

                // ========================================================
                // 8. TRẠNG THÁI PDF
                // ========================================================

                ViewBag.HasPdf =
                    !string.IsNullOrWhiteSpace(book.SourceFilePath)
                    &&
                    string.Equals(
                        book.SourceFileType,
                        "pdf",
                        StringComparison.OrdinalIgnoreCase);

                // ========================================================
                // 9. TỔNG SỐ TRANG TEXT
                // ========================================================

                ViewBag.TotalBookPages =
                    book.Pages?.Count ?? 0;

                // ========================================================
                // 10. THÔNG TIN FILE PDF
                // Không trả đường dẫn vật lý.
                // ========================================================

                ViewBag.PdfFileName =
                    ViewBag.HasPdf == true
                        ? "original.pdf"
                        : null;

                ViewBag.PdfSourceType =
                    ViewBag.HasPdf == true
                        ? book.SourceFileType
                        : null;

                // ========================================================
                // 11. RETURN VIEW
                // ========================================================

                return View(book);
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
                    "Lỗi khi tải chi tiết tài liệu. BookId={BookId}",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "Không thể tải thông tin tài liệu.");
            }
        }


        // ============================================================
        // CHỈNH SỬA TÀI LIỆU - GET
        // ============================================================

        // ============================================================
        // CHỈNH SỬA TÀI LIỆU - GET
        // ============================================================

        [Authorize(Policy = "Permission:Books.Edit")]
        [HttpGet]
        public async Task<IActionResult> Edit(
     string id,
     CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var book = await _context.Books
                .AsNoTracking()
                .AsSplitQuery()
                .Include(b => b.BookAuthors)
                .Include(b => b.BookCategories)
                .Include(b => b.BookPublishers)
                .Include(b => b.BookSubjects)
                .FirstOrDefaultAsync(
                    b => b.Id == id,
                    cancellationToken);

            if (book == null)
                return NotFound();

            // ============================================================
            // TỔNG SỐ TRANG THỰC TẾ
            // ============================================================

            int totalBookPages = await _context.Pages
                .AsNoTracking()
                .CountAsync(x => x.BookId == id, cancellationToken);

            ViewBag.TotalBookPages = totalBookPages;

            if ((!book.TotalPages.HasValue || book.TotalPages.Value <= 0)
                && totalBookPages > 0)
            {
                book.TotalPages = totalBookPages;
            }

            // ============================================================
            // AUTHORS
            // ============================================================

            ViewBag.Authors = await _context.Authors
                .AsNoTracking()
                .OrderByDescending(a => a.UpdatedAt ?? a.CreatedAt)
                .ThenBy(a => a.Name)
                .Select(a => new SelectListItem
                {
                    Value = a.Id,
                    Text = a.Name
                })
                .ToListAsync(cancellationToken);

            // ============================================================
            // CATEGORIES
            // ============================================================

            ViewBag.Categories = await _context.Categories
                .AsNoTracking()
                .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt)
                .ThenBy(c => c.Name)
                .Select(c => new SelectListItem
                {
                    Value = c.Id,
                    Text = c.Name
                })
                .ToListAsync(cancellationToken);

            // ============================================================
            // PUBLISHERS
            // ============================================================

            ViewBag.Publishers = await _context.Publishers
                .AsNoTracking()
                .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                .ThenBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id,
                    Text = p.Name
                })
                .ToListAsync(cancellationToken);

            // ============================================================
            // SUBJECTS
            // ============================================================

            ViewBag.Subjects = await _context.Subjects
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Name
                })
                .ToListAsync(cancellationToken);

            // ============================================================
            // WAREHOUSES
            // Chỉ lấy kho đang hoạt động và kho hiện tại của tài liệu.
            // ============================================================

            ViewBag.Warehouses = await _context.Warehouses
                .AsNoTracking()
                .Where(x => x.IsActive || x.Id == book.WarehouseId)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Code + " - " + x.Name
                })
                .ToListAsync(cancellationToken);

            // ============================================================
            // SELECTED AUTHORS
            // ============================================================

            var selectedAuthorIds = book.BookAuthors
                .Select(x => x.AuthorId)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (!string.IsNullOrWhiteSpace(book.AuthorId)
                && !selectedAuthorIds.Contains(book.AuthorId))
            {
                selectedAuthorIds.Add(book.AuthorId);
            }

            ViewBag.SelectedAuthors = selectedAuthorIds;

            // ============================================================
            // SELECTED CATEGORIES
            // ============================================================

            var selectedCategoryIds = book.BookCategories
                .Select(x => x.CategoryId)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (!string.IsNullOrWhiteSpace(book.CategoryId)
                && !selectedCategoryIds.Contains(book.CategoryId))
            {
                selectedCategoryIds.Add(book.CategoryId);
            }

            ViewBag.SelectedCategories = selectedCategoryIds;

            // ============================================================
            // SELECTED PUBLISHERS
            // ============================================================

            var selectedPublisherIds = book.BookPublishers
                .Select(x => x.PublisherId)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (!string.IsNullOrWhiteSpace(book.PublisherId)
                && !selectedPublisherIds.Contains(book.PublisherId))
            {
                selectedPublisherIds.Add(book.PublisherId);
            }

            ViewBag.SelectedPublishers = selectedPublisherIds;

            // ============================================================
            // SELECTED SUBJECTS
            // ============================================================

            ViewBag.SelectedSubjects = book.BookSubjects
                .Select(x => x.SubjectId)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            // ============================================================
            // PDF STATUS
            // ============================================================

            ViewBag.HasPdf =
                !string.IsNullOrWhiteSpace(book.SourceFilePath)
                && string.Equals(
                    book.SourceFileType,
                    "pdf",
                    StringComparison.OrdinalIgnoreCase);

            return View(book);
        }



        // ============================================================================
        // CHỈNH SỬA TÀI LIỆU - POST
        // ============================================================================

        // ============================================================================

        // ============================================================================

        [Authorize(Policy = "Permission:Books.Edit")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(600_000_000)]
        [RequestFormLimits(
ValueLengthLimit = int.MaxValue,
MultipartBodyLengthLimit = 600_000_000)]
        public async Task<IActionResult> Edit(
string id,
Book book,
List<string>? SelectedAuthorIds,
List<string>? SelectedCategoryIds,
List<string>? SelectedPublisherIds,
List<string>? SelectedSubjectIds,
IFormFile? ImageFile,
IFormFile? BookFile,
CancellationToken cancellationToken = default)
        {
            var total = Stopwatch.StartNew();

            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            if (id != book.Id)
                return NotFound();

            const long MAX_PDF_SIZE = 500L * 1024 * 1024;
            const long MAX_COVER_SIZE = 5L * 1024 * 1024;

            // ============================================================
            // 1. LOAD BOOK HIỆN TẠI
            // ============================================================

            var existingBook = await _context.Books
                .Include(b => b.BookAuthors)
                .Include(b => b.BookCategories)
                .Include(b => b.BookPublishers)
                .Include(b => b.BookSubjects)
                .FirstOrDefaultAsync(
                    b => b.Id == id,
                    cancellationToken);

            if (existingBook == null)
                return NotFound();

            // ============================================================
            // 1.1. SNAPSHOT DỮ LIỆU CŨ PHỤC VỤ ACTIVITY LOG
            // Phải thực hiện trước khi thay đổi existingBook.
            // ============================================================

            var oldValues = new
            {
                existingBook.Title,
                existingBook.Language,
                existingBook.Isbn,
                existingBook.PublishYear,
                existingBook.ReleaseDate,
                existingBook.DocumentType,
                existingBook.Quantity,
                existingBook.AccessionNumber,
                existingBook.PlaceOfPublication,
                existingBook.SeriesTitle,
                existingBook.VolumeNumber,
                existingBook.VolumeTitle,
                existingBook.OtherTitleInformation,
                existingBook.ShelfLocation,
                existingBook.WarehouseId,
                existingBook.Edition,
                existingBook.DeweyCode,
                existingBook.CallNumber,
                existingBook.CutterNumber,
                existingBook.PhysicalDescription,
                existingBook.Summary,
                existingBook.Keywords,
                existingBook.TotalPages,
                existingBook.Image,
                existingBook.SourceFilePath,
                existingBook.SourceFileType,
                existingBook.IsPageLimitEnabled,
                existingBook.MaxReadablePages,
                existingBook.IsConcurrentReadLimitEnabled,
                existingBook.MaxConcurrentReaders,
                existingBook.ReadingDurationDays,
                AuthorIds = existingBook.BookAuthors
                    .Select(x => x.AuthorId)
                    .ToList(),
                CategoryIds = existingBook.BookCategories
                    .Select(x => x.CategoryId)
                    .ToList(),
                PublisherIds = existingBook.BookPublishers
                    .Select(x => x.PublisherId)
                    .ToList(),
                SubjectIds = existingBook.BookSubjects
                    .Select(x => x.SubjectId)
                    .ToList()
            };

            // ============================================================
            // 2. REMOVE SYSTEM MODELSTATE
            // ============================================================

            ModelState.Remove(nameof(Book.Id));
            ModelState.Remove(nameof(Book.RowVersion));
            ModelState.Remove(nameof(Book.Slug));
            ModelState.Remove(nameof(Book.Image));
            ModelState.Remove(nameof(Book.SourceFilePath));
            ModelState.Remove(nameof(Book.SourceFileType));
            ModelState.Remove(nameof(Book.CreatedAt));
            ModelState.Remove(nameof(Book.UpdatedAt));
            ModelState.Remove(nameof(Book.IsDeleted));
            ModelState.Remove(nameof(Book.DeletedAt));
            ModelState.Remove(nameof(Book.Views));

            // ============================================================
            // 3. NORMALIZE IDS
            // ============================================================

            var authorIds =
                (SelectedAuthorIds ?? new List<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

            var categoryIds =
                (SelectedCategoryIds ?? new List<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

            var publisherIds =
                (SelectedPublisherIds ?? new List<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

            var subjectIds =
                (SelectedSubjectIds ?? new List<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

            // ============================================================
            // 3.1. CHUẨN HÓA CÁC FIELD TEXT
            // ============================================================

            book.Title = book.Title?.Trim() ?? string.Empty;

            book.Language =
                NormalizeText(book.Language) ?? "Tiếng Việt";

            book.PlaceOfPublication = NormalizeText(book.PlaceOfPublication);
            book.SeriesTitle = NormalizeText(book.SeriesTitle);
            book.VolumeNumber = NormalizeText(book.VolumeNumber);
            book.VolumeTitle = NormalizeText(book.VolumeTitle);
            book.OtherTitleInformation = NormalizeText(book.OtherTitleInformation);
            book.ShelfLocation = NormalizeText(book.ShelfLocation);
            book.Edition = NormalizeText(book.Edition);
            book.DeweyCode = NormalizeText(book.DeweyCode);
            book.CallNumber = NormalizeText(book.CallNumber);
            book.CutterNumber = NormalizeText(book.CutterNumber);
            book.PhysicalDescription = NormalizeText(book.PhysicalDescription);
            book.DocumentType = NormalizeText(book.DocumentType);
            book.Summary = NormalizeText(book.Summary);
            book.Keywords = NormalizeText(book.Keywords);

            // ============================================================
            // 3.2. CHUẨN HÓA VÀ KIỂM TRA KHO
            // Chỉ được chọn kho đang hoạt động.
            // Được phép giữ nguyên kho cũ nếu kho đó đã ngừng hoạt động.
            // ============================================================

            book.WarehouseId = string.IsNullOrWhiteSpace(book.WarehouseId)
                ? null
                : book.WarehouseId.Trim();

            if (!string.IsNullOrWhiteSpace(book.WarehouseId))
            {
                bool warehouseExists = await _context.Warehouses
                    .AsNoTracking()
                    .AnyAsync(
                        x => x.Id == book.WarehouseId && x.IsActive,
                        cancellationToken);

                bool isKeepingCurrentInactiveWarehouse =
                    string.Equals(
                        book.WarehouseId,
                        existingBook.WarehouseId,
                        StringComparison.Ordinal);

                if (!warehouseExists && !isKeepingCurrentInactiveWarehouse)
                {
                    ModelState.AddModelError(
                        nameof(Book.WarehouseId),
                        "Kho được chọn không tồn tại hoặc đã ngừng hoạt động.");
                }
            }

            // ============================================================
            // 4. REQUIRED RELATIONS
            // ============================================================

            if (authorIds.Count == 0)
            {
                ModelState.AddModelError(
                    "SelectedAuthorIds",
                    "Vui lòng chọn ít nhất một tác giả.");
            }

            if (categoryIds.Count == 0)
            {
                ModelState.AddModelError(
                    "SelectedCategoryIds",
                    "Vui lòng chọn ít nhất một thể loại.");
            }

            if (publisherIds.Count == 0)
            {
                ModelState.AddModelError(
                    "SelectedPublisherIds",
                    "Vui lòng chọn ít nhất một nhà xuất bản.");
            }

            // ============================================================
            // 5. VALIDATE AUTHOR
            // ============================================================

            var validAuthorIds =
                await _context.Authors
                    .AsNoTracking()
                    .Where(x => authorIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            if (validAuthorIds.Count != authorIds.Count)
            {
                ModelState.AddModelError(
                    "SelectedAuthorIds",
                    "Một hoặc nhiều tác giả không tồn tại.");
            }

            // ============================================================
            // 6. VALIDATE CATEGORY
            // ============================================================

            var validCategoryIds =
                await _context.Categories
                    .AsNoTracking()
                    .Where(x => categoryIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            if (validCategoryIds.Count != categoryIds.Count)
            {
                ModelState.AddModelError(
                    "SelectedCategoryIds",
                    "Một hoặc nhiều thể loại không tồn tại.");
            }

            // ============================================================
            // 7. VALIDATE PUBLISHER
            // ============================================================

            var validPublisherIds =
                await _context.Publishers
                    .AsNoTracking()
                    .Where(x => publisherIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            if (validPublisherIds.Count != publisherIds.Count)
            {
                ModelState.AddModelError(
                    "SelectedPublisherIds",
                    "Một hoặc nhiều nhà xuất bản không tồn tại.");
            }

            // ============================================================
            // 8. VALIDATE SUBJECT
            // ============================================================

            var validSubjectIds =
                await _context.Subjects
                    .AsNoTracking()
                    .Where(x =>
                        !x.IsDeleted &&
                        subjectIds.Contains(x.Id))
                    .Select(x => x.Id)
                    .ToListAsync(cancellationToken);

            if (validSubjectIds.Count != subjectIds.Count)
            {
                ModelState.AddModelError(
                    "SelectedSubjectIds",
                    "Một hoặc nhiều chủ đề không hợp lệ.");
            }

            // ============================================================
            // 9. LEGACY IDS
            // ============================================================

            book.AuthorId = validAuthorIds.FirstOrDefault();
            book.CategoryId = validCategoryIds.FirstOrDefault();
            book.PublisherId = validPublisherIds.FirstOrDefault();

            // Quan trọng: xóa Required error cũ
            ModelState.Remove(nameof(Book.AuthorId));
            ModelState.Remove(nameof(Book.CategoryId));
            ModelState.Remove(nameof(Book.PublisherId));

            // ============================================================
            // 10. ISBN
            // ============================================================

            book.Isbn = NormalizeIsbn(book.Isbn);

            if (!string.IsNullOrWhiteSpace(book.Isbn) &&
                !IsValidIsbn(book.Isbn))
            {
                ModelState.AddModelError(
                    nameof(Book.Isbn),
                    "ISBN không hợp lệ.");
            }

            // ============================================================
            // 11. ACCESSION NUMBER
            // ============================================================

            book.AccessionNumber =
                NormalizeText(book.AccessionNumber);

            if (!string.IsNullOrWhiteSpace(book.AccessionNumber) &&
                book.AccessionNumber.Length > 50)
            {
                ModelState.AddModelError(
                    nameof(Book.AccessionNumber),
                    "Số đăng ký cá biệt không được vượt quá 50 ký tự.");
            }

            if (!string.IsNullOrWhiteSpace(book.AccessionNumber))
            {
                bool accessionExists =
                    await _context.Books
                        .AsNoTracking()
                        .AnyAsync(
                            x =>
                                x.Id != id &&
                                x.AccessionNumber != null &&
                                x.AccessionNumber == book.AccessionNumber,
                            cancellationToken);

                if (accessionExists)
                {
                    ModelState.AddModelError(
                        nameof(Book.AccessionNumber),
                        $"Số đăng ký cá biệt \"{book.AccessionNumber}\" đã tồn tại.");
                }
            }

            // ============================================================
            // 12. PUBLISH YEAR
            // ============================================================

            if (book.PublishYear.HasValue &&
                (book.PublishYear.Value < 1800 ||
                 book.PublishYear.Value > 2100))
            {
                ModelState.AddModelError(
                    nameof(Book.PublishYear),
                    "Năm xuất bản phải từ 1800 đến 2100.");
            }

            // ============================================================
            // 13. RELEASE DATE
            // ============================================================

            if (book.ReleaseDate.HasValue &&
                book.ReleaseDate.Value.Date > DateTime.UtcNow.Date)
            {
                ModelState.AddModelError(
                    nameof(Book.ReleaseDate),
                    "Ngày phát hành không được lớn hơn ngày hiện tại.");
            }

            // ============================================================
            // 14. PDF
            // ============================================================

            if (BookFile != null && BookFile.Length > 0)
            {
                if (BookFile.Length > MAX_PDF_SIZE)
                {
                    ModelState.AddModelError(
                        "BookFile",
                        "Kích thước file PDF không được vượt quá 500MB.");
                }

                var extension =
                    Path.GetExtension(BookFile.FileName)
                        .ToLowerInvariant();

                if (extension != ".pdf")
                {
                    ModelState.AddModelError(
                        "BookFile",
                        "Chỉ được phép tải lên file PDF.");
                }
                else if (
                    BookFile.Length <= MAX_PDF_SIZE &&
                    !await IsPdfFileAsync(BookFile, cancellationToken))
                {
                    ModelState.AddModelError(
                        "BookFile",
                        "File không phải PDF hợp lệ.");
                }
            }

            // ============================================================
            // 15. IMAGE
            // ============================================================

            if (ImageFile != null && ImageFile.Length > 0)
            {
                if (ImageFile.Length > MAX_COVER_SIZE)
                {
                    ModelState.AddModelError(
                        "ImageFile",
                        "Ảnh bìa không được vượt quá 5MB.");
                }

                if (!IsSupportedImageExtension(ImageFile.FileName))
                {
                    ModelState.AddModelError(
                        "ImageFile",
                        "Ảnh bìa chỉ hỗ trợ JPG, JPEG, PNG hoặc WEBP.");
                }
                else if (
                    ImageFile.Length <= MAX_COVER_SIZE &&
                    !await IsSupportedImageFileAsync(ImageFile, cancellationToken))
                {
                    ModelState.AddModelError(
                        "ImageFile",
                        "File ảnh bìa không hợp lệ.");
                }
            }

            // ============================================================
            // GIỚI HẠN SỐ NGƯỜI ĐỌC ĐỒNG THỜI
            // Không sử dụng Quantity vì Quantity là số bản sách vật lý.
            // ============================================================

            if (book.MaxConcurrentReaders.HasValue &&
                (book.MaxConcurrentReaders.Value < 1 ||
                 book.MaxConcurrentReaders.Value > 100_000))
            {
                ModelState.AddModelError(
                    nameof(Book.MaxConcurrentReaders),
                    "Số người đọc đồng thời phải từ 1 đến 100.000.");
            }

            if (book.IsConcurrentReadLimitEnabled &&
                !book.MaxConcurrentReaders.HasValue)
            {
                ModelState.AddModelError(
                    nameof(Book.MaxConcurrentReaders),
                    "Vui lòng nhập số người đọc tối đa khi bật giới hạn.");
            }

            if (book.ReadingDurationDays.HasValue &&
                (book.ReadingDurationDays.Value < 1 ||
                 book.ReadingDurationDays.Value > 365))
            {
                ModelState.AddModelError(
                    nameof(Book.ReadingDurationDays),
                    "Thời hạn giữ lượt đọc phải từ 1 đến 365 ngày.");
            }

            if (book.IsConcurrentReadLimitEnabled &&
                !book.ReadingDurationDays.HasValue)
            {
                ModelState.AddModelError(
                    nameof(Book.ReadingDurationDays),
                    "Vui lòng nhập thời hạn giữ lượt đọc khi bật giới hạn.");
            }

            // ============================================================
            // GIỚI HẠN SỐ TRANG ĐỌC
            // ============================================================

            if (!book.IsPageLimitEnabled)
            {
                book.MaxReadablePages = null;
                ModelState.Remove(nameof(Book.MaxReadablePages));
            }
            else if (!book.MaxReadablePages.HasValue ||
                     book.MaxReadablePages.Value < 1 ||
                     book.MaxReadablePages.Value > 1_000_000)
            {
                ModelState.AddModelError(
                    nameof(Book.MaxReadablePages),
                    "Khi bật giới hạn, số trang tối đa phải từ 1 đến 1.000.000.");
            }

            // ============================================================
            // 16. MODEL VALIDATION
            // ============================================================

            if (!ModelState.IsValid)
            {
                await LoadEditViewDataAsync(
                    existingBook,
                    id,
                    cancellationToken);

                ViewBag.SelectedAuthors = authorIds;
                ViewBag.SelectedCategories = categoryIds;
                ViewBag.SelectedPublishers = publisherIds;
                ViewBag.SelectedSubjects = subjectIds;

                return View(book);
            }

            // ============================================================
            // 17. TRANSACTION
            // ============================================================

            await using var transaction =
                await _context.Database
                    .BeginTransactionAsync(
                        System.Data.IsolationLevel.Serializable,
                        cancellationToken);

            string? newCoverFilePath = null;
            string? pdfStorageFolder = null;
            string? tempPdfPath = null;
            string? oldPdfBackupPath = null;

            // Chỉ được rollback và dọn file nếu transaction chưa Commit.
            bool committed = false;

            try
            {
                // ========================================================
                // 17.1. KIỂM TRA LẠI ĐKCB TRONG TRANSACTION
                // Ngăn hai yêu cầu đồng thời lưu cùng một số đăng ký.
                // Không tự đổi số ĐKCB khi chỉnh sửa hoặc chuyển kho.
                // ========================================================

                bool warehouseChanged = !string.Equals(
                    existingBook.WarehouseId,
                    book.WarehouseId,
                    StringComparison.Ordinal);

                var finalAccessionNumber = NormalizeText(book.AccessionNumber);

                if (warehouseChanged && !string.IsNullOrWhiteSpace(book.WarehouseId))
                {
                    var destinationWarehouse = await _context.Warehouses
                        .FirstOrDefaultAsync(
                            x => x.Id == book.WarehouseId && x.IsActive,
                            cancellationToken);

                    if (destinationWarehouse == null)
                        throw new InvalidOperationException("Kho mới không tồn tại hoặc đã ngừng hoạt động.");

                    var prefix = destinationWarehouse.AccessionPrefix?.Trim().ToUpperInvariant();
                    if (string.IsNullOrWhiteSpace(prefix))
                        throw new InvalidOperationException("Kho mới chưa cấu hình Ký hiệu ĐKCB.");

                    var numberLength = Math.Clamp(destinationWarehouse.AccessionNumberLength, 4, 12);
                    var nextNumber = Math.Max(1L, destinationWarehouse.NextAccessionNumber);

                    // Chuyển kho luôn cấp số mới theo kho đích, không giữ số của kho cũ.
                    finalAccessionNumber = prefix + nextNumber.ToString(
                        "D" + numberLength,
                        CultureInfo.InvariantCulture);

                    if (finalAccessionNumber.Length > 50)
                        throw new InvalidOperationException("Số đăng ký cá biệt được tạo vượt quá 50 ký tự. Hãy kiểm tra tiền tố kho.");

                    bool generatedNumberExists = await _context.Books
                        .AsNoTracking()
                        .AnyAsync(
                            x => x.Id != id && x.AccessionNumber != null &&
                                 x.AccessionNumber == finalAccessionNumber,
                            cancellationToken);

                    if (generatedNumberExists)
                        throw new InvalidOperationException($"Số ĐKCB {finalAccessionNumber} đã tồn tại. Hãy kiểm tra bộ đếm kho.");

                    destinationWarehouse.NextAccessionNumber = checked(nextNumber + 1);
                    destinationWarehouse.UpdatedAt = DateTime.UtcNow;
                }
                else
                {
                    // Không chuyển kho: giữ số cũ nếu form để trống; cho phép sửa thủ công.
                    if (string.IsNullOrWhiteSpace(finalAccessionNumber))
                        finalAccessionNumber = NormalizeText(existingBook.AccessionNumber);

                    if (!string.IsNullOrWhiteSpace(finalAccessionNumber))
                    {
                        if (finalAccessionNumber.Length > 50)
                            throw new InvalidOperationException("Số đăng ký cá biệt không được vượt quá 50 ký tự.");

                        bool duplicateAccession = await _context.Books
                            .AsNoTracking()
                            .AnyAsync(
                                x => x.Id != id && x.AccessionNumber != null &&
                                     x.AccessionNumber == finalAccessionNumber,
                                cancellationToken);

                        if (duplicateAccession)
                            throw new InvalidOperationException($"Số đăng ký cá biệt '{finalAccessionNumber}' đã được sử dụng.");

                        bool accessionChanged = !string.Equals(
                            NormalizeText(existingBook.AccessionNumber),
                            finalAccessionNumber,
                            StringComparison.OrdinalIgnoreCase);

                        if (accessionChanged && !string.IsNullOrWhiteSpace(book.WarehouseId))
                        {
                            var currentWarehouse = await _context.Warehouses
                                .FirstOrDefaultAsync(x => x.Id == book.WarehouseId, cancellationToken);
                            var currentPrefix = currentWarehouse?.AccessionPrefix?.Trim().ToUpperInvariant();

                            if (currentWarehouse != null && !string.IsNullOrWhiteSpace(currentPrefix) &&
                                finalAccessionNumber.StartsWith(currentPrefix, StringComparison.OrdinalIgnoreCase))
                            {
                                var numericPart = finalAccessionNumber.Substring(currentPrefix.Length);
                                if (long.TryParse(numericPart, NumberStyles.None, CultureInfo.InvariantCulture, out var usedNumber) &&
                                    usedNumber >= Math.Max(1L, currentWarehouse.NextAccessionNumber))
                                {
                                    currentWarehouse.NextAccessionNumber = checked(usedNumber + 1);
                                    currentWarehouse.UpdatedAt = DateTime.UtcNow;
                                }
                            }
                        }
                    }
                }

                // ========================================================
                // 18. UPDATE BOOK
                //
                // LƯU Ý: KHÔNG gán Description.
                // Mô tả hiển thị do BE tự tổng hợp khi trả API,
                // không ghi đè cột Description từ form.
                // ========================================================

                existingBook.Title = book.Title;
                existingBook.Language = book.Language;
                existingBook.Quantity = book.Quantity;
                existingBook.Isbn = book.Isbn;
                existingBook.ReleaseDate = book.ReleaseDate;
                existingBook.PublishYear = book.PublishYear;
                existingBook.PlaceOfPublication = book.PlaceOfPublication;
                existingBook.SeriesTitle = book.SeriesTitle;
                existingBook.VolumeNumber = book.VolumeNumber;
                existingBook.VolumeTitle = book.VolumeTitle;
                existingBook.OtherTitleInformation = book.OtherTitleInformation;
                existingBook.ShelfLocation = book.ShelfLocation;
                existingBook.WarehouseId = book.WarehouseId;
                existingBook.Edition = book.Edition;
                existingBook.DeweyCode = book.DeweyCode;
                existingBook.CallNumber = book.CallNumber;
                existingBook.CutterNumber = book.CutterNumber;
                existingBook.Keywords = book.Keywords;
                existingBook.TotalPages = book.TotalPages;
                existingBook.IsPageLimitEnabled = book.IsPageLimitEnabled;
                existingBook.IsConcurrentReadLimitEnabled =
                    book.IsConcurrentReadLimitEnabled;

                // Khi tắt giới hạn và form không gửi giá trị (null), giữ
                // cấu hình cũ để lần bật lại không mất số lượng đã nhập.
                if (book.MaxConcurrentReaders.HasValue ||
                    book.IsConcurrentReadLimitEnabled)
                {
                    existingBook.MaxConcurrentReaders =
                        book.MaxConcurrentReaders;
                }

                // Giữ cấu hình thời hạn cũ khi tắt giới hạn và form không gửi giá trị.
                // Khi bật giới hạn, giá trị đã được kiểm tra bắt buộc ở phần validation.
                if (book.ReadingDurationDays.HasValue ||
                    book.IsConcurrentReadLimitEnabled)
                {
                    existingBook.ReadingDurationDays =
                        book.ReadingDurationDays;
                }

                existingBook.MaxReadablePages =
                    book.IsPageLimitEnabled
                        ? book.MaxReadablePages
                        : null;

                existingBook.PhysicalDescription = book.PhysicalDescription;
                existingBook.DocumentType = book.DocumentType;
                existingBook.AccessionNumber = finalAccessionNumber;
                existingBook.Summary = book.Summary;

                // Legacy IDs
                existingBook.AuthorId = validAuthorIds.First();
                existingBook.CategoryId = validCategoryIds.First();
                existingBook.PublisherId = validPublisherIds.First();

                existingBook.UpdatedAt = DateTime.UtcNow;

                // Ghi nhận cán bộ chỉnh sửa từ phiên đăng nhập.
                // Không nhận thông tin người chỉnh sửa từ form.
                existingBook.UpdatedByUserId =
                    User.FindFirstValue(ClaimTypes.NameIdentifier);

                existingBook.UpdatedByName =
                    User.FindFirstValue("FullName")
                    ?? User.Identity?.Name
                    ?? "Không xác định";

                // ========================================================
                // 19. BOOK AUTHORS
                // ========================================================

                _context.BookAuthors.RemoveRange(
                    existingBook.BookAuthors);

                _context.BookAuthors.AddRange(
                    validAuthorIds.Select(
                        authorId =>
                            new BookAuthor
                            {
                                BookId = id,
                                AuthorId = authorId
                            }));

                // ========================================================
                // 20. BOOK CATEGORIES
                // ========================================================

                _context.BookCategories.RemoveRange(
                    existingBook.BookCategories);

                _context.BookCategories.AddRange(
                    validCategoryIds.Select(
                        categoryId =>
                            new BookCategory
                            {
                                BookId = id,
                                CategoryId = categoryId
                            }));

                // ========================================================
                // 21. BOOK PUBLISHERS
                // ========================================================

                _context.BookPublishers.RemoveRange(
                    existingBook.BookPublishers);

                _context.BookPublishers.AddRange(
                    validPublisherIds.Select(
                        publisherId =>
                            new BookPublisher
                            {
                                BookId = id,
                                PublisherId = publisherId
                            }));

                // ========================================================
                // 22. BOOK SUBJECTS
                // ========================================================

                _context.BookSubjects.RemoveRange(
                    existingBook.BookSubjects);

                if (validSubjectIds.Count > 0)
                {
                    _context.BookSubjects.AddRange(
                        validSubjectIds.Select(
                            subjectId =>
                                new BookSubject
                                {
                                    BookId = id,
                                    SubjectId = subjectId
                                }));
                }

                // ========================================================
                // 23. ẢNH BÌA
                // ========================================================

                if (ImageFile != null && ImageFile.Length > 0)
                {
                    var uploadDir =
                        Path.Combine(
                            _env.WebRootPath,
                            "uploads",
                            "books");

                    Directory.CreateDirectory(uploadDir);

                    var extension =
                        Path.GetExtension(ImageFile.FileName)
                            .ToLowerInvariant();

                    var fileName = $"{Guid.NewGuid():N}{extension}";

                    newCoverFilePath =
                        Path.Combine(uploadDir, fileName);

                    await using var imageStream =
                        new FileStream(
                            newCoverFilePath,
                            FileMode.CreateNew,
                            FileAccess.Write,
                            FileShare.None,
                            64 * 1024,
                            useAsync: true);

                    await ImageFile.CopyToAsync(
                        imageStream,
                        cancellationToken);

                    await imageStream.FlushAsync(cancellationToken);

                    existingBook.Image = $"/uploads/books/{fileName}";
                }

                // ========================================================
                // 24. PDF MỚI
                // ========================================================

                if (BookFile != null && BookFile.Length > 0)
                {
                    pdfStorageFolder =
                        Path.Combine(
                            _env.ContentRootPath,
                            "Storage",
                            "Books",
                            id);

                    Directory.CreateDirectory(pdfStorageFolder);

                    var finalPdfPath =
                        Path.Combine(pdfStorageFolder, "original.pdf");

                    tempPdfPath =
                        Path.Combine(
                            pdfStorageFolder,
                            $".upload-{Guid.NewGuid():N}.tmp");

                    await using (
                        var pdfStream =
                            new FileStream(
                                tempPdfPath,
                                FileMode.CreateNew,
                                FileAccess.Write,
                                FileShare.None,
                                1024 * 1024,
                                useAsync: true))
                    {
                        await BookFile.CopyToAsync(
                            pdfStream,
                            cancellationToken);

                        await pdfStream.FlushAsync(cancellationToken);
                    }

                    // Backup PDF cũ
                    if (System.IO.File.Exists(finalPdfPath))
                    {
                        oldPdfBackupPath =
                            Path.Combine(
                                pdfStorageFolder,
                                $".backup-{Guid.NewGuid():N}.pdf");

                        System.IO.File.Move(
                            finalPdfPath,
                            oldPdfBackupPath);
                    }

                    System.IO.File.Move(
                        tempPdfPath,
                        finalPdfPath);

                    tempPdfPath = null;

                    existingBook.SourceFilePath =
                        Path.Combine(
                            "Storage",
                            "Books",
                            id,
                            "original.pdf")
                        .Replace("\\", "/");

                    existingBook.SourceFileType = "pdf";
                }

                // ========================================================
                // 25. SAVE BOOK
                // ========================================================

                await _context.SaveChangesAsync(cancellationToken);

                // ========================================================
                // 25.1. ĐỒNG BỘ SLOT ĐỌC ĐỒNG THỜI
                // ========================================================

                if (existingBook.IsConcurrentReadLimitEnabled)
                {
                    if (!existingBook.MaxConcurrentReaders.HasValue)
                    {
                        throw new InvalidOperationException(
                            "Chưa cấu hình số người đọc tối đa.");
                    }

                    await SyncBookReadingSlotsAsync(
                        existingBook.Id,
                        existingBook.MaxConcurrentReaders.Value,
                        cancellationToken);
                }

                // ========================================================
                // 26. MARC21
                // ========================================================

                await _marc21Service.RegenerateAsync(id);

                await _context.SaveChangesAsync(cancellationToken);

                // ========================================================
                // 27. COMMIT
                // ========================================================

                await transaction.CommitAsync(cancellationToken);
                committed = true;

                // ========================================================
                // 27.1. ACTIVITY LOG
                // Chỉ ghi nhật ký sau khi cập nhật DB thành công.
                // ========================================================

                await LogBookActivityAsync(
                    action: "Update",
                    description: $"Cập nhật tài liệu: {existingBook.Title}",
                    book: existingBook,
                    oldValues: oldValues,
                    newValues: new
                    {
                        existingBook.Title,
                        existingBook.Language,
                        existingBook.Isbn,
                        existingBook.PublishYear,
                        existingBook.ReleaseDate,
                        existingBook.DocumentType,
                        existingBook.Quantity,
                        existingBook.AccessionNumber,
                        existingBook.PlaceOfPublication,
                        existingBook.SeriesTitle,
                        existingBook.VolumeNumber,
                        existingBook.VolumeTitle,
                        existingBook.OtherTitleInformation,
                        existingBook.ShelfLocation,
                        existingBook.WarehouseId,
                        existingBook.Edition,
                        existingBook.DeweyCode,
                        existingBook.CallNumber,
                        existingBook.CutterNumber,
                        existingBook.PhysicalDescription,
                        existingBook.Summary,
                        existingBook.Keywords,
                        existingBook.TotalPages,
                        existingBook.Image,
                        existingBook.SourceFilePath,
                        existingBook.SourceFileType,
                        existingBook.IsPageLimitEnabled,
                        existingBook.MaxReadablePages,
                        existingBook.IsConcurrentReadLimitEnabled,
                        existingBook.MaxConcurrentReaders,
                        existingBook.ReadingDurationDays,
                        AuthorIds = validAuthorIds,
                        CategoryIds = validCategoryIds,
                        PublisherIds = validPublisherIds,
                        SubjectIds = validSubjectIds
                    });

                // PDF backup không cần nữa
                TryDeleteFile(oldPdfBackupPath);
                oldPdfBackupPath = null;

                total.Stop();

                _logger.LogInformation(
                    "BOOK EDIT SUCCESS. BookId={BookId}, " +
                    "Authors={Authors}, Categories={Categories}, " +
                    "Publishers={Publishers}, Subjects={Subjects}, " +
                    "Time={Time}ms",
                    id,
                    validAuthorIds.Count,
                    validCategoryIds.Count,
                    validPublisherIds.Count,
                    validSubjectIds.Count,
                    total.ElapsedMilliseconds);

                TempData["Success"] =
                    "Đã cập nhật tài liệu thành công.";

                return RedirectToAction(
                    nameof(Edit),
                    new { id });
            }
            catch (Exception ex)
            {
                // Nếu Commit đã thành công thì không được rollback,
                // xóa ảnh mới hoặc khôi phục PDF cũ.
                if (committed)
                {
                    _logger.LogError(
                        ex,
                        "BOOK EDIT POST-COMMIT PROCESSING FAILED. BookId={BookId}",
                        id);

                    // Việc cập nhật dữ liệu đã hoàn tất trong database.
                    // Trả về thành công để tránh người dùng gửi lại thao tác.
                    TempData["Success"] =
                        "Đã cập nhật tài liệu thành công.";

                    return RedirectToAction(
                        nameof(Edit),
                        new { id });
                }

                try
                {
                    await transaction.RollbackAsync(
                        CancellationToken.None);
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(
                        rollbackEx,
                        "BOOK EDIT ROLLBACK FAILED. BookId={BookId}",
                        id);
                }

                // Xóa PDF tạm
                TryDeleteFile(tempPdfPath);

                // ========================================================
                // RESTORE PDF CŨ
                // ========================================================

                if (!string.IsNullOrWhiteSpace(pdfStorageFolder))
                {
                    var finalPdfPath =
                        Path.Combine(
                            pdfStorageFolder,
                            "original.pdf");

                    try
                    {
                        if (!string.IsNullOrWhiteSpace(oldPdfBackupPath) &&
                            System.IO.File.Exists(oldPdfBackupPath))
                        {
                            TryDeleteFile(finalPdfPath);

                            System.IO.File.Move(
                                oldPdfBackupPath,
                                finalPdfPath);

                            oldPdfBackupPath = null;
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        _logger.LogError(
                            restoreEx,
                            "Không thể khôi phục PDF cũ. BookId={BookId}",
                            id);
                    }
                }

                // Xóa ảnh mới
                TryDeleteFile(newCoverFilePath);

                _logger.LogError(
                    ex,
                    "BOOK EDIT FAILED. BookId={BookId}",
                    id);

                TempData["Error"] =
                    "Không thể cập nhật tài liệu.";

                return RedirectToAction(
                    nameof(Edit),
                    new { id });
            }
        }


        private async Task LoadEditViewDataAsync(
     Book book,
     string id,
     CancellationToken cancellationToken)
        {
            ViewBag.TotalBookPages = await _context.Pages
                .AsNoTracking()
                .CountAsync(x => x.BookId == id, cancellationToken);

            ViewBag.Authors = await _context.Authors
                .AsNoTracking()
                .OrderBy(a => a.Name)
                .Select(a => new SelectListItem
                {
                    Value = a.Id,
                    Text = a.Name
                })
                .ToListAsync(cancellationToken);

            ViewBag.Categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .Select(c => new SelectListItem
                {
                    Value = c.Id,
                    Text = c.Name
                })
                .ToListAsync(cancellationToken);

            ViewBag.Publishers = await _context.Publishers
                .AsNoTracking()
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem
                {
                    Value = p.Id,
                    Text = p.Name
                })
                .ToListAsync(cancellationToken);

            ViewBag.Subjects = await _context.Subjects
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Name
                })
                .ToListAsync(cancellationToken);

            // Kho đang hoạt động và kho hiện tại của tài liệu.
            // Không làm mất lựa chọn cũ nếu kho đã bị ngừng hoạt động.
            ViewBag.Warehouses = await _context.Warehouses
                .AsNoTracking()
                .Where(x => x.IsActive || x.Id == book.WarehouseId)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Code + " - " + x.Name
                })
                .ToListAsync(cancellationToken);

            ViewBag.HasPdf =
                !string.IsNullOrWhiteSpace(book.SourceFilePath)
                && string.Equals(
                    book.SourceFileType,
                    "pdf",
                    StringComparison.OrdinalIgnoreCase);
        }



        // ============================================================
        // SOFT DELETE
        // Đưa sách vào thùng rác
        // KHÔNG XÓA PDF GỐC
        // ============================================================


        [Authorize(Policy = "Permission:Books.Delete")]
        [HttpDelete]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAjax(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return Json(new
                {
                    success = false,
                    message = "Mã tài liệu không hợp lệ."
                });
            }

            var book = await _context.Books
                .FirstOrDefaultAsync(
                    x => x.Id == id && !x.IsDeleted,
                    cancellationToken);

            if (book == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            // ========================================================
            // SNAPSHOT DỮ LIỆU CŨ PHỤC VỤ ACTIVITY LOG
            // ========================================================

            var oldValues = new
            {
                book.Id,
                book.Title,
                book.Language,
                book.Isbn,
                book.PublishYear,
                book.DocumentType,
                book.Quantity,
                book.AccessionNumber,
                book.Image,
                book.SourceFilePath,
                book.SourceFileType,
                book.IsDeleted,
                book.DeletedAt,
                book.UpdatedAt
            };

            string? originalImagePath = null;
            string? movedImagePath = null;
            string? originalImageUrl = book.Image;

            bool imageMoved = false;
            bool databaseSaved = false;

            try
            {
                // ========================================================
                // CHUYỂN ẢNH BÌA SANG THƯ MỤC ĐÃ XÓA
                // ========================================================

                if (!string.IsNullOrWhiteSpace(book.Image))
                {
                    try
                    {
                        string webRootPath = Path.GetFullPath(
                            _env.WebRootPath);

                        string normalizedImageUrl = book.Image
                            .Trim()
                            .Replace('\\', '/');

                        // Chỉ chấp nhận ảnh trong các thư mục ảnh sách.
                        string[] allowedImagePrefixes =
                        {
                    "/uploads/books/",
                    "/images/books/"
                };

                        bool isAllowedImagePath =
                            allowedImagePrefixes.Any(prefix =>
                                normalizedImageUrl.StartsWith(
                                    prefix,
                                    StringComparison.OrdinalIgnoreCase));

                        if (!isAllowedImagePath)
                        {
                            _logger.LogWarning(
                                "Đường dẫn ảnh bìa không nằm trong thư mục cho phép. BookId={BookId}, Image={Image}",
                                id,
                                book.Image);
                        }
                        else
                        {
                            string relativeImagePath =
                                normalizedImageUrl.TrimStart('/')
                                    .Replace(
                                        '/',
                                        Path.DirectorySeparatorChar);

                            originalImagePath = Path.GetFullPath(
                                Path.Combine(
                                    webRootPath,
                                    relativeImagePath));

                            // Kiểm tra đường dẫn thực tế không vượt ra ngoài wwwroot.
                            string webRootPrefix =
                                webRootPath.TrimEnd(
                                    Path.DirectorySeparatorChar,
                                    Path.AltDirectorySeparatorChar)
                                + Path.DirectorySeparatorChar;

                            bool isInsideWebRoot =
                                originalImagePath.StartsWith(
                                    webRootPrefix,
                                    OperatingSystem.IsWindows()
                                        ? StringComparison.OrdinalIgnoreCase
                                        : StringComparison.Ordinal);

                            if (!isInsideWebRoot)
                            {
                                _logger.LogWarning(
                                    "Đường dẫn ảnh bìa vượt ra ngoài wwwroot. BookId={BookId}, Image={Image}",
                                    id,
                                    book.Image);

                                originalImagePath = null;
                            }
                            else if (System.IO.File.Exists(originalImagePath))
                            {
                                string backupDir = Path.Combine(
                                    webRootPath,
                                    "images",
                                    "deleted_books");

                                Directory.CreateDirectory(backupDir);

                                string extension =
                                    Path.GetExtension(originalImagePath);

                                string fileName =
                                    $"{Path.GetFileNameWithoutExtension(originalImagePath)}_{Guid.NewGuid():N}{extension}";

                                movedImagePath = Path.Combine(
                                    backupDir,
                                    fileName);

                                // Không ghi đè file đã tồn tại.
                                System.IO.File.Move(
                                    originalImagePath,
                                    movedImagePath);

                                imageMoved = true;

                                book.Image =
                                    "/images/deleted_books/" + fileName;
                            }
                        }
                    }
                    catch (Exception imageEx)
                    {
                        _logger.LogWarning(
                            imageEx,
                            "Không thể chuyển ảnh bìa sang thư mục deleted_books. BookId={BookId}",
                            id);

                        // Không chặn soft delete chỉ vì lỗi ảnh.
                        // Giữ nguyên đường dẫn ảnh trong database.
                        book.Image = originalImageUrl;
                        imageMoved = false;
                        originalImagePath = null;
                        movedImagePath = null;
                    }
                }

                // ========================================================
                // SOFT DELETE
                // ========================================================

                book.IsDeleted = true;
                book.DeletedAt = DateTime.UtcNow;
                book.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(cancellationToken);

                // Đánh dấu database đã lưu thành công.
                databaseSaved = true;

                // ========================================================
                // ACTIVITY LOG
                // Chỉ ghi nhật ký sau khi soft delete thành công.
                // Không dùng cancellationToken của request để tránh
                // request bị hủy làm gián đoạn việc ghi nhật ký.
                // ========================================================

                await LogBookActivityAsync(
                    action: "Delete",
                    description: $"Chuyển tài liệu vào thùng rác: {book.Title}",
                    book: book,
                    oldValues: oldValues,
                    newValues: new
                    {
                        book.Id,
                        book.Title,
                        book.Image,
                        book.IsDeleted,
                        book.DeletedAt,
                        book.UpdatedAt
                    },
                    cancellationToken: CancellationToken.None);

                _logger.LogInformation(
                    "Soft delete tài liệu thành công. BookId={BookId}",
                    id);

                return Json(new
                {
                    success = true,
                    message =
                        $"Đã chuyển tài liệu \"{book.Title}\" vào thùng rác."
                });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // ========================================================
                // KHÔNG HOÀN TÁC NẾU DATABASE ĐÃ LƯU THÀNH CÔNG
                // ========================================================

                if (!databaseSaved && imageMoved)
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(movedImagePath) &&
                            !string.IsNullOrWhiteSpace(originalImagePath) &&
                            System.IO.File.Exists(movedImagePath))
                        {
                            string? originalDirectory =
                                Path.GetDirectoryName(originalImagePath);

                            if (!string.IsNullOrWhiteSpace(originalDirectory))
                            {
                                Directory.CreateDirectory(originalDirectory);
                            }

                            if (!System.IO.File.Exists(originalImagePath))
                            {
                                System.IO.File.Move(
                                    movedImagePath,
                                    originalImagePath);
                            }
                            else
                            {
                                _logger.LogWarning(
                                    "Không thể khôi phục ảnh vì file gốc đã tồn tại. BookId={BookId}, OriginalPath={OriginalPath}",
                                    id,
                                    originalImagePath);
                            }
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        _logger.LogError(
                            restoreEx,
                            "Không thể khôi phục ảnh sau khi thao tác xóa bị hủy. BookId={BookId}",
                            id);
                    }
                }

                return StatusCode(
                    499,
                    new
                    {
                        success = false,
                        message = "Thao tác xóa đã bị hủy."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Soft delete tài liệu thất bại. BookId={BookId}",
                    id);

                // ========================================================
                // KHÔI PHỤC ẢNH NẾU DATABASE CHƯA LƯU THÀNH CÔNG
                // ========================================================

                if (!databaseSaved && imageMoved)
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(movedImagePath) &&
                            !string.IsNullOrWhiteSpace(originalImagePath) &&
                            System.IO.File.Exists(movedImagePath))
                        {
                            string? originalDirectory =
                                Path.GetDirectoryName(originalImagePath);

                            if (!string.IsNullOrWhiteSpace(originalDirectory))
                            {
                                Directory.CreateDirectory(originalDirectory);
                            }

                            if (!System.IO.File.Exists(originalImagePath))
                            {
                                System.IO.File.Move(
                                    movedImagePath,
                                    originalImagePath);
                            }
                            else
                            {
                                _logger.LogWarning(
                                    "Không thể khôi phục ảnh vì file gốc đã tồn tại. BookId={BookId}, OriginalPath={OriginalPath}",
                                    id,
                                    originalImagePath);
                            }
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        _logger.LogError(
                            restoreEx,
                            "Không thể khôi phục ảnh sau khi soft delete thất bại. BookId={BookId}",
                            id);
                    }
                }

                // Nếu database đã lưu nhưng phát sinh lỗi ở bước sau,
                // không được báo xóa thất bại hoặc hoàn tác file.
                if (databaseSaved)
                {
                    return Json(new
                    {
                        success = true,
                        message =
                            $"Đã chuyển tài liệu \"{book.Title}\" vào thùng rác."
                    });
                }

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể xóa tài liệu. Vui lòng thử lại."
                    });
            }
        }






        // ============================================================
        // THÙNG RÁC TÀI LIỆU
        // GET: /Books/Deleted
        // ============================================================

        [Authorize(Policy = "Permission:Books.Delete")]
        [HttpGet]
        public async Task<IActionResult> Deleted(
            CancellationToken cancellationToken = default)
        {
            try
            {
                var deletedBooks = await _context.Books
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Where(b => b.IsDeleted)

                    // Chỉ tải các quan hệ được sử dụng trên Trash.cshtml.
                    .Include(b => b.Author)
                    .Include(b => b.Category)
                    .Include(b => b.Publisher)

                    .OrderByDescending(b => b.DeletedAt)
                    .ThenByDescending(b => b.Id)

                    .ToListAsync(cancellationToken);

                _logger.LogInformation(
                    "Tải thùng rác thành công. Total={Total}",
                    deletedBooks.Count);

                return View("Deleted", deletedBooks);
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
                    "Không thể tải trang thùng rác tài liệu.");

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "Không thể tải thùng rác tài liệu. Vui lòng kiểm tra nhật ký hệ thống.");
            }
        }



        //  Khôi phục sách


        [Authorize(Policy = "Permission:Books.Delete")]
        [HttpPost]
        public async Task<IActionResult> Restore(
            string id,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã tài liệu không hợp lệ."
                });
            }

            var book = await _context.Books
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (book == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            if (!book.IsDeleted)
            {
                return Json(new
                {
                    success = true,
                    message = "Tài liệu hiện không ở trạng thái đã xóa."
                });
            }

            // ========================================================
            // SNAPSHOT DỮ LIỆU CŨ PHỤC VỤ ACTIVITY LOG
            // ========================================================

            var oldValues = new
            {
                book.Id,
                book.Title,
                book.Language,
                book.Isbn,
                book.PublishYear,
                book.DocumentType,
                book.Quantity,
                book.AccessionNumber,
                book.Image,
                book.SourceFilePath,
                book.SourceFileType,
                book.IsDeleted,
                book.DeletedAt,
                book.UpdatedAt
            };

            string? originalImageUrl = book.Image;
            string? oldImagePath = null;
            string? newImagePath = null;

            bool imageMoved = false;
            bool databaseSaved = false;

            try
            {
                // ========================================================
                // KHÔI PHỤC ẢNH BÌA
                // ========================================================

                if (!string.IsNullOrWhiteSpace(book.Image) &&
                    book.Image.StartsWith(
                        "/images/deleted_books/",
                        StringComparison.OrdinalIgnoreCase))
                {
                    oldImagePath = GetSafeBookImagePath(book.Image);

                    if (oldImagePath == null)
                    {
                        _logger.LogWarning(
                            "Invalid deleted-book image path. BookId={BookId}, Image={Image}",
                            id,
                            book.Image);

                        return BadRequest(new
                        {
                            success = false,
                            message =
                                "Đường dẫn ảnh không hợp lệ; chưa khôi phục tài liệu."
                        });
                    }

                    if (System.IO.File.Exists(oldImagePath))
                    {
                        string fileName = Path.GetFileName(oldImagePath);

                        string restoreDirectory = Path.GetFullPath(
                            Path.Combine(
                                _env.WebRootPath!,
                                "images",
                                "books"));

                        Directory.CreateDirectory(restoreDirectory);

                        newImagePath = Path.GetFullPath(
                            Path.Combine(
                                restoreDirectory,
                                fileName));

                        // Kiểm tra đường dẫn đích nằm trong thư mục ảnh sách.
                        if (!IsPathInsideDirectory(
                            newImagePath,
                            restoreDirectory))
                        {
                            return BadRequest(new
                            {
                                success = false,
                                message =
                                    "Đường dẫn ảnh khôi phục không hợp lệ."
                            });
                        }

                        // Không ghi đè ảnh khác đã tồn tại.
                        if (System.IO.File.Exists(newImagePath))
                        {
                            return Conflict(new
                            {
                                success = false,
                                message =
                                    "Ảnh cùng tên đã tồn tại; chưa khôi phục tài liệu."
                            });
                        }

                        // Di chuyển ảnh về thư mục ảnh sách.
                        System.IO.File.Move(
                            oldImagePath,
                            newImagePath);

                        imageMoved = true;

                        book.Image = "/images/books/" + fileName;
                    }
                    else
                    {
                        // Không chặn khôi phục bản ghi khi ảnh đã mất.
                        _logger.LogWarning(
                            "Deleted-book image file not found. BookId={BookId}, Image={Image}",
                            id,
                            book.Image);
                    }
                }

                // ========================================================
                // RESTORE BOOK
                // ========================================================

                book.IsDeleted = false;
                book.DeletedAt = null;
                book.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync(cancellationToken);

                // Database đã lưu thành công.
                databaseSaved = true;

                // ========================================================
                // ACTIVITY LOG
                // Chỉ ghi nhật ký sau khi khôi phục DB thành công.
                // ========================================================

                await LogBookActivityAsync(
                    action: "Restore",
                    description: $"Khôi phục tài liệu: {book.Title}",
                    book: book,
                    oldValues: oldValues,
                    newValues: new
                    {
                        book.Id,
                        book.Title,
                        book.Image,
                        book.IsDeleted,
                        book.DeletedAt,
                        book.UpdatedAt
                    },
                    cancellationToken: CancellationToken.None);

                _logger.LogInformation(
                    "Khôi phục tài liệu thành công. BookId={BookId}",
                    id);

                return Json(new
                {
                    success = true,
                    message = $"Đã khôi phục tài liệu: {book.Title}"
                });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // ========================================================
                // KHÔNG HOÀN TÁC NẾU DATABASE ĐÃ LƯU THÀNH CÔNG
                // ========================================================

                if (!databaseSaved && imageMoved)
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(oldImagePath) &&
                            !string.IsNullOrWhiteSpace(newImagePath) &&
                            System.IO.File.Exists(newImagePath))
                        {
                            string? oldDirectory =
                                Path.GetDirectoryName(oldImagePath);

                            if (!string.IsNullOrWhiteSpace(oldDirectory))
                            {
                                Directory.CreateDirectory(oldDirectory);
                            }

                            if (!System.IO.File.Exists(oldImagePath))
                            {
                                System.IO.File.Move(
                                    newImagePath,
                                    oldImagePath);
                            }
                            else
                            {
                                _logger.LogWarning(
                                    "Không thể hoàn tác di chuyển ảnh vì file trong thùng rác đã tồn tại. BookId={BookId}",
                                    id);
                            }
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        _logger.LogError(
                            restoreEx,
                            "Không thể hoàn tác di chuyển ảnh khi khôi phục bị hủy. BookId={BookId}",
                            id);
                    }
                }

                return StatusCode(
                    499,
                    new
                    {
                        success = false,
                        message = "Thao tác khôi phục đã bị hủy."
                    });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Khôi phục tài liệu thất bại. BookId={BookId}",
                    id);

                // ========================================================
                // HOÀN TÁC DI CHUYỂN ẢNH NẾU DATABASE CHƯA LƯU
                // ========================================================

                if (!databaseSaved && imageMoved)
                {
                    try
                    {
                        if (!string.IsNullOrWhiteSpace(oldImagePath) &&
                            !string.IsNullOrWhiteSpace(newImagePath) &&
                            System.IO.File.Exists(newImagePath))
                        {
                            string? oldDirectory =
                                Path.GetDirectoryName(oldImagePath);

                            if (!string.IsNullOrWhiteSpace(oldDirectory))
                            {
                                Directory.CreateDirectory(oldDirectory);
                            }

                            if (!System.IO.File.Exists(oldImagePath))
                            {
                                System.IO.File.Move(
                                    newImagePath,
                                    oldImagePath);
                            }
                            else
                            {
                                _logger.LogWarning(
                                    "Không thể hoàn tác di chuyển ảnh vì file trong thùng rác đã tồn tại. BookId={BookId}",
                                    id);
                            }
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        _logger.LogError(
                            restoreEx,
                            "Không thể hoàn tác di chuyển ảnh sau khi khôi phục thất bại. BookId={BookId}",
                            id);
                    }
                }

                // Database đã lưu thành công thì vẫn trả về thành công.
                if (databaseSaved)
                {
                    return Json(new
                    {
                        success = true,
                        message = $"Đã khôi phục tài liệu: {book.Title}"
                    });
                }

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể khôi phục tài liệu. Vui lòng thử lại."
                    });
            }
        }







        // ============================================================
        // XÓA VĨNH VIỄN TÀI LIỆU
        // ============================================================

        [Authorize(Policy = "Permission:Books.Delete")]
        [HttpDelete]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PermanentDelete(
      string id,
      CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return Json(new
                {
                    success = false,
                    message = "Mã tài liệu không hợp lệ."
                });
            }

            // ============================================================
            // 1. LOAD BOOK
            // ============================================================

            var book = await _context.Books
                .Include(x => x.Pages)
                .Include(x => x.BookSubjects)
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (book == null)
            {
                return Json(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            string bookTitle = string.IsNullOrWhiteSpace(book.Title)
                ? "Tài liệu"
                : book.Title;

            // ============================================================
            // 1.1. SNAPSHOT DỮ LIỆU CŨ PHỤC VỤ ACTIVITY LOG
            // Lưu trước khi xóa bản ghi khỏi database.
            // ============================================================

            var oldValues = new
            {
                book.Id,
                book.Title,
                book.Language,
                book.Isbn,
                book.PublishYear,
                book.ReleaseDate,
                book.DocumentType,
                book.Quantity,
                book.AccessionNumber,
                book.PlaceOfPublication,
                book.Edition,
                book.DeweyCode,
                book.CallNumber,
                book.CutterNumber,
                book.PhysicalDescription,
                book.Summary,
                book.Keywords,
                book.TotalPages,
                book.Image,
                book.SourceFilePath,
                book.SourceFileType,
                book.IsDeleted,
                book.DeletedAt,
                book.IsPageLimitEnabled,
                book.MaxReadablePages,
                SubjectIds = book.BookSubjects?
                    .Select(x => x.SubjectId)
                    .ToList() ?? new List<string>(),
                PageCount = book.Pages?.Count ?? 0
            };

            // ============================================================
            // 2. VALIDATE PATHS BEFORE DATABASE CHANGES
            // ============================================================

            string? webRootPath = _env.WebRootPath;

            if (string.IsNullOrWhiteSpace(webRootPath))
            {
                _logger.LogError(
                    "Không xác định được WebRootPath khi xóa tài liệu. BookId={BookId}",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message = "Không thể xác định thư mục lưu trữ."
                    });
            }

            string? coverPath = null;
            string contentFolder;
            string pdfStorageFolder;

            try
            {
                string normalizedWebRoot = Path.GetFullPath(webRootPath);

                // Chỉ cho phép xóa ảnh trong các thư mục ảnh sách đã quy định.
                if (!string.IsNullOrWhiteSpace(book.Image))
                {
                    string normalizedImage = book.Image.Trim()
                        .Replace('\\', '/');

                    const string booksPrefix = "/images/books/";
                    const string deletedBooksPrefix = "/images/deleted_books/";
                    const string uploadsBooksPrefix = "/uploads/books/";

                    bool isBooksImage = normalizedImage.StartsWith(
                        booksPrefix,
                        StringComparison.OrdinalIgnoreCase);

                    bool isDeletedBooksImage = normalizedImage.StartsWith(
                        deletedBooksPrefix,
                        StringComparison.OrdinalIgnoreCase);

                    bool isUploadsBooksImage = normalizedImage.StartsWith(
                        uploadsBooksPrefix,
                        StringComparison.OrdinalIgnoreCase);

                    if (isBooksImage || isDeletedBooksImage || isUploadsBooksImage)
                    {
                        string fileName = normalizedImage[
                            (normalizedImage.LastIndexOf('/') + 1)..];

                        bool validFileName =
                            !string.IsNullOrWhiteSpace(fileName) &&
                            fileName != "." &&
                            fileName != ".." &&
                            fileName.IndexOfAny(
                                Path.GetInvalidFileNameChars()) < 0 &&
                            !fileName.Contains('/') &&
                            !fileName.Contains('\\') &&
                            !fileName.Contains(':');

                        if (!validFileName)
                        {
                            _logger.LogWarning(
                                "Bỏ qua ảnh có tên file không hợp lệ. BookId={BookId}",
                                id);
                        }
                        else
                        {
                            string[] allowedImageSegments = isUploadsBooksImage
                                ? new[] { "uploads", "books" }
                                : new[]
                                {
                              "images",
                              isBooksImage ? "books" : "deleted_books"
                                };

                            string allowedImageRoot = Path.GetFullPath(
                                Path.Combine(
                                    new[] { normalizedWebRoot }
                                        .Concat(allowedImageSegments)
                                        .ToArray()));

                            string candidatePath = Path.GetFullPath(
                                Path.Combine(
                                    allowedImageRoot,
                                    fileName));

                            if (IsPathInsideDirectory(
                                candidatePath,
                                allowedImageRoot))
                            {
                                coverPath = candidatePath;
                            }
                            else
                            {
                                _logger.LogWarning(
                                    "Bỏ qua ảnh nằm ngoài thư mục cho phép. BookId={BookId}",
                                    id);
                            }
                        }
                    }
                    else
                    {
                        // Không xóa đường dẫn không thuộc thư mục ảnh sách cho phép.
                        _logger.LogWarning(
                            "Bỏ qua đường dẫn ảnh không thuộc thư mục cho phép. BookId={BookId}",
                            id);
                    }
                }

                // ID phải là một thành phần đường dẫn, không được chứa thư mục con.
                if (id == "." ||
                    id == ".." ||
                    id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    id.Contains('/') ||
                    id.Contains('\\') ||
                    id.Contains(':'))
                {
                    _logger.LogWarning(
                        "Từ chối xóa tài liệu do mã tài liệu không an toàn. BookId={BookId}",
                        id);

                    return Json(new
                    {
                        success = false,
                        message = "Mã tài liệu không hợp lệ."
                    });
                }

                string contentRoot = Path.GetFullPath(
                    Path.Combine(
                        normalizedWebRoot,
                        "uploads",
                        "book-content"));

                contentFolder = Path.GetFullPath(
                    Path.Combine(contentRoot, id));

                if (!IsPathInsideDirectory(contentFolder, contentRoot))
                {
                    _logger.LogError(
                        "Đường dẫn nội dung tài liệu không an toàn. BookId={BookId}",
                        id);

                    return StatusCode(
                        StatusCodes.Status500InternalServerError,
                        new
                        {
                            success = false,
                            message = "Đường dẫn lưu trữ tài liệu không hợp lệ."
                        });
                }

                string storageRoot = Path.GetFullPath(
                    Path.Combine(
                        _env.ContentRootPath,
                        "Storage",
                        "Books"));

                pdfStorageFolder = Path.GetFullPath(
                    Path.Combine(storageRoot, id));

                if (!IsPathInsideDirectory(
                    pdfStorageFolder,
                    storageRoot))
                {
                    _logger.LogError(
                        "Đường dẫn PDF không an toàn. BookId={BookId}",
                        id);

                    return StatusCode(
                        StatusCodes.Status500InternalServerError,
                        new
                        {
                            success = false,
                            message = "Đường dẫn lưu trữ PDF không hợp lệ."
                        });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể xác thực đường dẫn khi xóa tài liệu. BookId={BookId}",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message = "Không thể xác thực đường dẫn lưu trữ."
                    });
            }

            // ============================================================
            // 3. DATABASE TRANSACTION
            // ============================================================

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    cancellationToken);

            try
            {
                // 4. COMMENT REACTIONS + COMMENTS

                var comments = await _context.Comments
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (comments.Count > 0)
                {
                    var commentIds = comments
                        .Select(x => x.Id)
                        .ToList();

                    var commentReactions =
                        await _context.CommentReactions
                            .Where(x => commentIds.Contains(x.CommentId))
                            .ToListAsync(cancellationToken);

                    if (commentReactions.Count > 0)
                    {
                        _context.CommentReactions.RemoveRange(
                            commentReactions);
                    }

                    _context.Comments.RemoveRange(comments);
                }

                // 5. FAVORITES

                var favorites = await _context.Favorites
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (favorites.Count > 0)
                {
                    _context.Favorites.RemoveRange(favorites);
                }

                // 6. BOOKMARKS

                var bookmarks = await _context.Bookmarks
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookmarks.Count > 0)
                {
                    _context.Bookmarks.RemoveRange(bookmarks);
                }

                // 7. BOOK NOTES

                var bookNotes = await _context.BookNotes
                    .IgnoreQueryFilters()
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookNotes.Count > 0)
                {
                    _context.BookNotes.RemoveRange(bookNotes);
                }

                // 8. BOOK RATINGS

                var ratings = await _context.BookRatings
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (ratings.Count > 0)
                {
                    _context.BookRatings.RemoveRange(ratings);
                }

                // 9. USER BOOK READS

                var userBookReads = await _context.UserBookReads
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (userBookReads.Count > 0)
                {
                    _context.UserBookReads.RemoveRange(userBookReads);
                }

                // 10. BOOK BORROWS

                var bookBorrows = await _context.BookBorrows
                    .IgnoreQueryFilters()
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookBorrows.Count > 0)
                {
                    _context.BookBorrows.RemoveRange(bookBorrows);
                }

                // 11. BOOK RENTALS

                var bookRentals = await _context.BookRentals
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookRentals.Count > 0)
                {
                    _context.BookRentals.RemoveRange(bookRentals);
                }

                // 12. BOOK AUTHORS

                var bookAuthors = await _context.BookAuthors
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookAuthors.Count > 0)
                {
                    _context.BookAuthors.RemoveRange(bookAuthors);
                }

                // 13. BOOK CATEGORIES

                var bookCategories = await _context.BookCategories
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookCategories.Count > 0)
                {
                    _context.BookCategories.RemoveRange(bookCategories);
                }

                // 14. BOOK PUBLISHERS

                var bookPublishers = await _context.BookPublishers
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                if (bookPublishers.Count > 0)
                {
                    _context.BookPublishers.RemoveRange(bookPublishers);
                }

                // 15–16. MARC SUBFIELDS + MARC RECORDS

                var marcRecords = await _context.MarcRecords
                    .Where(x => x.BookId == id)
                    .ToListAsync(cancellationToken);

                var marcRecordIds = marcRecords
                    .Select(x => x.Id)
                    .ToList();

                if (marcRecordIds.Count > 0)
                {
                    var marcSubfields = await _context.MarcSubfields
                        .Where(x => marcRecordIds.Contains(x.MarcRecordId))
                        .ToListAsync(cancellationToken);

                    if (marcSubfields.Count > 0)
                    {
                        _context.MarcSubfields.RemoveRange(marcSubfields);
                    }

                    _context.MarcRecords.RemoveRange(marcRecords);
                }

                // 17. BOOK SUBJECTS

                if (book.BookSubjects != null &&
                    book.BookSubjects.Count > 0)
                {
                    _context.BookSubjects.RemoveRange(book.BookSubjects);
                }

                // 18. PAGES

                if (book.Pages != null &&
                    book.Pages.Count > 0)
                {
                    _context.Pages.RemoveRange(book.Pages);
                }

                // 19. DELETE BOOK

                _context.Books.Remove(book);

                // 20. SAVE DATABASE

                await _context.SaveChangesAsync(cancellationToken);

                // 21. COMMIT DATABASE

                await transaction.CommitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(
                        rollbackException,
                        "Rollback thất bại khi hủy xóa tài liệu. BookId={BookId}",
                        id);
                }

                return StatusCode(
                    499,
                    new
                    {
                        success = false,
                        message = "Thao tác xóa đã bị hủy."
                    });
            }
            catch (Exception ex)
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(
                        rollbackException,
                        "Rollback thất bại khi xóa tài liệu. BookId={BookId}",
                        id);
                }

                _logger.LogError(
                    ex,
                    "Xóa vĩnh viễn tài liệu thất bại. BookId={BookId}, Title={Title}",
                    id,
                    bookTitle);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    new
                    {
                        success = false,
                        message =
                            "Không thể xóa vĩnh viễn tài liệu. Vui lòng thử lại."
                    });
            }

            // ============================================================
            // 21.1. ACTIVITY LOG
            // Ghi nhật ký sau khi database đã commit thành công.
            // Không phụ thuộc vào entity Book còn tồn tại trong database.
            // ============================================================

            await LogBookActivityAsync(
                action: "PermanentDelete",
                description: $"Xóa vĩnh viễn tài liệu: {bookTitle}",
                book: book,
                oldValues: oldValues,
                newValues: new
                {
                    Id = id,
                    Title = bookTitle,
                    IsDeleted = true,
                    PermanentlyDeleted = true
                },
                cancellationToken: CancellationToken.None);

            // ============================================================
            // 22–24. CLEAN UP FILES AFTER DATABASE COMMIT
            //
            // Không trả lỗi database sau khi commit thành công chỉ vì
            // một file hoặc thư mục không xóa được.
            // ============================================================

            try
            {
                TryDeleteFile(coverPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Xóa ảnh bìa thất bại sau khi xóa tài liệu. BookId={BookId}",
                    id);
            }

            try
            {
                TryDeleteDirectory(contentFolder);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Xóa thư mục nội dung thất bại sau khi xóa tài liệu. BookId={BookId}",
                    id);
            }

            try
            {
                TryDeleteDirectory(pdfStorageFolder);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Xóa thư mục PDF thất bại sau khi xóa tài liệu. BookId={BookId}",
                    id);
            }

            // 25. LOG SUCCESS

            _logger.LogInformation(
                "Xóa vĩnh viễn tài liệu thành công. BookId={BookId}, Title={Title}",
                id,
                bookTitle);

            return Json(new
            {
                success = true,
                message = $"Đã xóa vĩnh viễn \"{bookTitle}\"."
            });
        }


        // Đặt helper này trong class BooksController,
        // bên ngoài hàm PermanentDelete.
        private static bool IsPathInsideDirectory(
            string fullPath,
            string directoryPath)
        {
            string root = Path.GetFullPath(directoryPath)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);

            string candidate = Path.GetFullPath(fullPath);

            StringComparison comparison = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (string.Equals(candidate, root, comparison))
            {
                return true;
            }

            string prefix = root + Path.DirectorySeparatorChar;

            return candidate.StartsWith(prefix, comparison);
        }


        // ============================================================
        // ADMIN XEM PDF GỐC
        //
        // PDF nằm ngoài wwwroot nên không thể mở trực tiếp bằng URL.
        // Chỉ admin mới được truy cập action này.
        // ============================================================
        [Authorize(Policy = "Permission:Books.ViewPdf")]
        [HttpGet]
        public async Task<IActionResult> ViewPdf(
      string id,
      CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var book = await _context.Books
                .AsNoTracking()
                .Where(x =>
                    x.Id == id &&
                    !x.IsDeleted)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.SourceFilePath,
                    x.SourceFileType
                })
                .FirstOrDefaultAsync(
                    cancellationToken);

            if (book == null)
                return NotFound();

            // ========================================================
            // KIỂM TRA CÓ PDF
            // ========================================================

            if (string.IsNullOrWhiteSpace(book.SourceFilePath) ||
                !string.Equals(
                    book.SourceFileType,
                    "pdf",
                    StringComparison.OrdinalIgnoreCase))
            {
                return NotFound();
            }

            // ========================================================
            // CHUYỂN STORAGE PATH -> FULL PATH
            // ========================================================

            string relativePath =
                book.SourceFilePath
                    .Replace(
                        '/',
                        Path.DirectorySeparatorChar)
                    .Replace(
                        '\\',
                        Path.DirectorySeparatorChar)
                    .TrimStart(
                        Path.DirectorySeparatorChar);

            string fullPath =
                Path.GetFullPath(
                    Path.Combine(
                        _env.ContentRootPath,
                        relativePath));

            // ========================================================
            // CHỈ CHO PHÉP FILE NẰM TRONG
            // Storage/Books/{BookId}/
            // ========================================================

            string allowedFolder =
                Path.GetFullPath(
                    Path.Combine(
                        _env.ContentRootPath,
                        "Storage",
                        "Books",
                        book.Id));

            string allowedPrefix =
                allowedFolder.TrimEnd(
                    Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!fullPath.StartsWith(
                    allowedPrefix,
                    StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Đường dẫn PDF admin không hợp lệ. BookId={BookId}",
                    id);

                return BadRequest(
                    "Đường dẫn file PDF không hợp lệ.");
            }

            // ========================================================
            // KIỂM TRA FILE
            // ========================================================

            if (!System.IO.File.Exists(fullPath))
            {
                return NotFound(
                    "Không tìm thấy file PDF trên hệ thống.");
            }

            // ========================================================
            // MỞ FILE
            //
            // QUAN TRỌNG:
            // Cho phép Read + Write + Delete sharing.
            //
            // Nhờ đó nếu admin đang mở PDF trên trình duyệt
            // thì vẫn có thể upload/thay PDF mới.
            // ========================================================

            var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 64 * 1024,
                useAsync: true);

            Response.Headers["X-Content-Type-Options"] =
                "nosniff";

            return File(
                stream,
                "application/pdf",
                enableRangeProcessing: true);
        }


        [Authorize(Policy = "Permission:Books.View")]
        [HttpGet]
        public async Task<IActionResult> SearchAjax(
            string? keyword,
            string mode = "all",
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var sw = Stopwatch.StartNew();

            try
            {
                keyword = keyword?.Trim();

                // Giới hạn độ dài từ khóa
                if (!string.IsNullOrEmpty(keyword) && keyword.Length > 250)
                {
                    keyword = keyword[..250];
                }

                // Chuẩn hóa phân trang
                page = Math.Max(1, page);
                pageSize = Math.Clamp(pageSize, 1, 20);

                mode = string.IsNullOrWhiteSpace(mode)
                    ? "all"
                    : mode.Trim().ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(keyword))
                {
                    return Ok(new
                    {
                        success = true,
                        keyword = "",
                        mode,
                        total = 0,
                        page,
                        pageSize,
                        returned = 0,
                        hasMore = false,
                        elapsed = 0L,
                        data = Array.Empty<BookSearchResult>()
                    });
                }

                var request = new BookSearchRequest
                {
                    Keyword = keyword,
                    Mode = mode,
                    Page = page,
                    PageSize = pageSize,
                    Highlight = true,
                    IncludeDeleted = false
                };

                var result = await _bookSearchService.SearchAsync(
                    request,
                    cancellationToken);

                sw.Stop();

                var hasMore = (long)page * pageSize < result.TotalCount;

                _logger.LogInformation(
                    "BookSearch Keyword={Keyword} Mode={Mode} Total={Total} Returned={Returned} Time={Elapsed}ms",
                    keyword,
                    mode,
                    result.TotalCount,
                    result.Items.Count,
                    sw.ElapsedMilliseconds);

                return Ok(new
                {
                    success = true,
                    keyword,
                    mode,
                    total = result.TotalCount,
                    page,
                    pageSize,
                    returned = result.Items.Count,
                    hasMore,
                    elapsed = sw.ElapsedMilliseconds,
                    data = result.Items
                });
            }
            catch (OperationCanceledException)
            {
                return NoContent();
            }
            catch (Exception ex)
            {
                sw.Stop();

                _logger.LogError(
                    ex,
                    "SearchAjax failed. Keyword={Keyword}, Mode={Mode}",
                    keyword,
                    mode);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Đã xảy ra lỗi trong quá trình tìm kiếm tài liệu."
                });
            }
        }





        // =====================================
        // XEM MARC21
        // =====================================
        [Authorize(Policy = "Permission:Books.View")]
        [HttpGet]
        public async Task<IActionResult> Marc(string id)
        {
            var book =
                await _context.Books
                    .Include(x => x.MarcRecords)
                    .ThenInclude(x => x.Subfields)
                    .FirstOrDefaultAsync(
                        x => x.Id == id);

            if (book == null)
            {
                return NotFound();
            }

            return View(book);
        }



        [Authorize(Policy = "Permission:Books.View")]
        [HttpGet]
        public async Task<IActionResult> Search(
            string keyword = "",
            string mode = "all",

            // Thông tin thư mục
            string? title = null,
            string? author = null,
            string? authorId = null,
            string? publisher = null,
            string? publisherId = null,
            string? categoryId = null,
            string? subject = null,
            string? subjectId = null,

            // Thông tin định danh
            string? isbn = null,
            string? accessionNumber = null,
            string? deweyCode = null,
            string? callNumber = null,

            // MARC21
            string? marcTag = null,
            string? marcCode = null,
            string? marcValue = null,

            // Bộ lọc tình trạng
            bool available = false,
            bool onlyUnavailable = false,
            bool onlyOnline = false,

            // Bộ lọc loại tài liệu
            string? type = null,
            string? documentType = null,
            string? language = null,

            // Bộ lọc năm xuất bản
            int? fromYear = null,
            int? toYear = null,

            // Sắp xếp
            string sort = "relevance",

            // Phân trang
            int page = 1,
            int pageSize = 20,

            CancellationToken cancellationToken = default)
        {
            // =====================================================
            // 1. NORMALIZE INPUT
            // =====================================================

            keyword = keyword?.Trim() ?? string.Empty;

            if (keyword.Length > 250)
            {
                keyword = keyword[..250];
            }

            mode = string.IsNullOrWhiteSpace(mode)
                ? "all"
                : mode.Trim().ToLowerInvariant();

            sort = string.IsNullOrWhiteSpace(sort)
                ? "relevance"
                : sort.Trim().ToLowerInvariant();

            // Phân trang: tối đa 50 kết quả/trang
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 10, 50);

            // Chuẩn hóa các chuỗi đầu vào
            title = title?.Trim();
            author = author?.Trim();
            authorId = authorId?.Trim();

            publisher = publisher?.Trim();
            publisherId = publisherId?.Trim();

            categoryId = categoryId?.Trim();

            subject = subject?.Trim();
            subjectId = subjectId?.Trim();

            isbn = isbn?.Trim();
            accessionNumber = accessionNumber?.Trim();
            deweyCode = deweyCode?.Trim();
            callNumber = callNumber?.Trim();

            marcTag = marcTag?.Trim();
            marcCode = marcCode?.Trim();
            marcValue = marcValue?.Trim();

            type = type?.Trim();
            documentType = documentType?.Trim();
            language = language?.Trim();

            // =====================================================
            // 2. VALIDATE FILTERS
            // =====================================================

            if (available && onlyUnavailable)
            {
                return BadRequest(
                    "Không thể đồng thời chọn tài liệu còn trong kho và tài liệu đã hết trong kho.");
            }

            // Kiểm tra năm xuất bản
            if (fromYear.HasValue &&
                (fromYear.Value < 0 || fromYear.Value > 2100))
            {
                fromYear = null;
            }

            if (toYear.HasValue &&
                (toYear.Value < 0 || toYear.Value > 2100))
            {
                toYear = null;
            }

            if (fromYear.HasValue &&
                toYear.HasValue &&
                fromYear.Value > toYear.Value)
            {
                return BadRequest(
                    "Năm xuất bản bắt đầu không được lớn hơn năm kết thúc.");
            }

            // =====================================================
            // 3. BUILD SEARCH REQUEST
            // =====================================================

            var request = new BookSearchRequest
            {
                // BASIC SEARCH
                Keyword = keyword,
                Mode = mode,

                // BIBLIOGRAPHIC INFORMATION
                Title = title,

                Author = author,
                AuthorId = authorId,

                Publisher = publisher,
                PublisherId = publisherId,

                CategoryId = categoryId,

                Subject = subject,
                SubjectId = subjectId,

                // IDENTIFICATION
                Isbn = isbn,
                AccessionNumber = accessionNumber,
                DeweyCode = deweyCode,
                CallNumber = callNumber,

                // MARC21
                MarcTag = marcTag,
                MarcCode = marcCode,
                MarcValue = marcValue,

                // FILTERS
                OnlyAvailable = available,
                OnlyUnavailable = onlyUnavailable,
                OnlyOnline = onlyOnline,

                Type = type,
                DocumentType = documentType,
                Language = language,

                FromYear = fromYear,
                ToYear = toYear,

                // OPTIONS
                Highlight = true,

                // Không nhận IncludeDeleted từ query string.
                // Tài liệu đã xóa được xử lý qua luồng riêng
                // có kiểm tra quyền phù hợp.
                IncludeDeleted = false,

                // SORTING
                Sort = sort,

                // PAGINATION
                Page = page,
                PageSize = pageSize
            };

            // =====================================================
            // 4. EXECUTE SEARCH
            // =====================================================

            var result = await _bookSearchService.SearchAsync(
                request,
                cancellationToken);

            // =====================================================
            // 5. BUILD VIEW MODEL
            // =====================================================

            var vm = new BookSearchPageViewModel
            {
                // BASIC
                Keyword = keyword,
                Mode = mode,

                // BIBLIOGRAPHIC INFORMATION
                Title = title,

                Author = author,
                AuthorId = authorId,

                Publisher = publisher,
                PublisherId = publisherId,

                Category = categoryId,
                CategoryId = categoryId,

                Subject = subject,
                SubjectId = subjectId,

                // IDENTIFICATION
                Isbn = isbn,
                AccessionNumber = accessionNumber,
                DeweyCode = deweyCode,
                CallNumber = callNumber,

                // MARC21
                MarcTag = marcTag,
                MarcCode = marcCode,
                MarcValue = marcValue,

                // PUBLICATION
                FromYear = fromYear,
                ToYear = toYear,
                Language = language,

                // DOCUMENT FILTERS
                Type = type,
                DocumentType = documentType,

                OnlyAvailable = available,
                OnlyUnavailable = onlyUnavailable,
                OnlyOnline = onlyOnline,

                // OPTIONS
                Highlight = true,
                IncludeDeleted = false,

                // SORTING
                Sort = sort,

                // PAGINATION
                Page = page,
                PageSize = pageSize,
                Total = result.TotalCount,

                // RESULT
                Items = result.Items
            };

            // =====================================================
            // 6. VIEWBAG - GIỮ TƯƠNG THÍCH VỚI VIEW HIỆN TẠI
            // =====================================================

            ViewBag.Available = available;
            ViewBag.OnlyUnavailable = onlyUnavailable;
            ViewBag.OnlyOnline = onlyOnline;

            ViewBag.FromYear = fromYear;
            ViewBag.ToYear = toYear;

            ViewBag.Sort = sort;

            ViewBag.Title = title;

            ViewBag.Author = author;
            ViewBag.AuthorId = authorId;

            ViewBag.Publisher = publisher;
            ViewBag.PublisherId = publisherId;

            ViewBag.CategoryId = categoryId;

            ViewBag.Subject = subject;
            ViewBag.SubjectId = subjectId;

            ViewBag.Isbn = isbn;
            ViewBag.AccessionNumber = accessionNumber;
            ViewBag.DeweyCode = deweyCode;
            ViewBag.CallNumber = callNumber;

            ViewBag.MarcTag = marcTag;
            ViewBag.MarcCode = marcCode;
            ViewBag.MarcValue = marcValue;

            ViewBag.Type = type;
            ViewBag.DocumentType = documentType;
            ViewBag.Language = language;

            // =====================================================
            // 7. LOAD CATEGORIES
            // =====================================================

            ViewBag.Categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            // =====================================================
            // 8. RETURN VIEW
            // =====================================================

            return View(vm);
        }




        private string? GetSafeBookImagePath(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(_env.WebRootPath) ||
                string.IsNullOrWhiteSpace(imagePath))
            {
                return null;
            }

            string normalized = imagePath.Trim().Replace('\\', '/');

            const string booksPrefix = "/images/books/";
            const string deletedPrefix = "/images/deleted_books/";

            string directoryName;

            if (normalized.StartsWith(
                    booksPrefix,
                    StringComparison.OrdinalIgnoreCase))
            {
                directoryName = "books";
            }
            else if (normalized.StartsWith(
                         deletedPrefix,
                         StringComparison.OrdinalIgnoreCase))
            {
                directoryName = "deleted_books";
            }
            else
            {
                return null;
            }

            string fileName = normalized[(normalized.LastIndexOf('/') + 1)..];

            if (string.IsNullOrWhiteSpace(fileName) ||
                fileName == "." ||
                fileName == ".." ||
                fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                fileName.Contains('/') ||
                fileName.Contains('\\') ||
                fileName.Contains(':'))
            {
                return null;
            }

            string allowedDirectory = Path.GetFullPath(
                Path.Combine(
                    _env.WebRootPath,
                    "images",
                    directoryName));

            string fullPath = Path.GetFullPath(
                Path.Combine(allowedDirectory, fileName));

            return IsPathInsideDirectory(fullPath, allowedDirectory)
                ? fullPath
                : null;
        }

        private async Task LoadWarehousesAsync(
    CancellationToken cancellationToken = default)
        {
            ViewBag.Warehouses = await _context.Warehouses
                .AsNoTracking()
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .Select(x => new SelectListItem
                {
                    Value = x.Id,
                    Text = x.Code + " - " + x.Name
                })
                .ToListAsync(cancellationToken);
        }
    }
}
