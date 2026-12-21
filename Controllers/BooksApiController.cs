using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using System.Security.Claims;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.DTOs.Reading;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services.Books.Search;
using ThuVienDienTuApi.Services.Books;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Services.Audit;
using iText.Kernel.Pdf;

namespace ThuVienDienTuApi.ApiControllers
{
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [Route("api/books")]
    [ApiController]
    public class BooksApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly INotificationService _notificationService;
        private readonly IBookSearchService _bookSearchService;

        private readonly IMembershipService _membershipService;
        private readonly IExpireService _expireService;
        private readonly IActivityLogService _activityLogService;
        private readonly ILogger<BooksApiController> _logger;
        private readonly IConfiguration _configuration;

        // Khách chưa đăng nhập chỉ được xem trước 5 trang đầu.
        private const int AnonymousPreviewPageLimit = 5;

        public BooksApiController(
      AppDbContext context,
      IWebHostEnvironment env,
      INotificationService notificationService,
      IMembershipService membershipService,
      IExpireService expireService,
      IBookSearchService bookSearchService,
      IActivityLogService activityLogService,
      ILogger<BooksApiController> logger,
      IConfiguration configuration)
        {
            _context = context;
            _env = env;
            _notificationService = notificationService;
            _membershipService = membershipService;
            _expireService = expireService;
            _bookSearchService = bookSearchService;
            _activityLogService = activityLogService;
            _logger = logger;
            _configuration = configuration;
        }


        private async Task LogActivitySafelyAsync(ActivityLogRequest request)
        {
            try
            {
                await _activityLogService.LogAsync(
                    request,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Nhật ký không được làm gián đoạn nghiệp vụ đọc sách.
                _logger.LogError(
                    ex,
                    "Không thể ghi nhật ký hoạt động đọc sách. Action: {Action}, EntityId: {EntityId}",
                    request.Action,
                    request.EntityId);
            }
        }

        private ActivityLogRequest CreateReadingActivity(
            string action,
            string userId,
            string? bookId,
            string? bookTitle,
            string description,
            object? oldValues = null,
            object? newValues = null)
        {
            return new ActivityLogRequest
            {
                UserId = userId,
                UserName = User.Identity?.Name,
                FullName = User.FindFirstValue("FullName"),
                UserRole = User.FindFirstValue(ClaimTypes.Role),
                Action = action,
                Module = "Books",
                Description = description,
                EntityType = "Book",
                EntityId = bookId,
                EntityName = bookTitle,
                OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                IsSuccess = true
            };
        }

        // ==========================================
        // GET ALL BOOKS
        // Mô tả tự động, không lưu DB
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAll(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 10,
            [FromQuery] string? type = null,
            [FromQuery] bool? vip = null,
            [FromQuery] string? sortBy = "views",
            [FromQuery] string? category = null,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            IQueryable<Book> query = _context.Books
                .AsNoTracking()
                .Where(b => !b.IsDeleted);

            // Lọc loại tài liệu
            if (!string.IsNullOrWhiteSpace(type))
            {
                query = query.Where(b => b.Type == type);
            }

            // Lọc thể loại
            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(b =>
                    b.BookCategories.Any(c =>
                        c.Category != null &&
                        c.Category.Name == category));
            }

            // Sắp xếp
            query = sortBy?.ToLowerInvariant() switch
            {
                "newest" => query.OrderByDescending(b => b.CreatedAt),
                "views" => query.OrderByDescending(b => b.Views),
                _ => query.OrderByDescending(b => b.CreatedAt)
            };

            var totalItems = await query.CountAsync(cancellationToken);

            var totalPages = (int)Math.Ceiling(
                totalItems / (double)pageSize);

            // Lấy dữ liệu trang hiện tại
            var rows = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .AsSplitQuery()
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.Type,
                    b.DocumentType,
                    b.Views,
                    b.Quantity,
                    b.Slug,
                    b.CreatedAt,

                    // Thông tin file nguồn
                    b.SourceFilePath,
                    b.SourceFileType,

                    // Trạng thái PDF để frontend hiển thị nhãn
                    HasPdfContent =
                        !string.IsNullOrWhiteSpace(b.SourceFilePath) &&
                        b.SourceFileType != null &&
                        b.SourceFileType.ToLower() == "pdf",

                    // Giữ mô tả cũ để tương thích
                    LegacyDescription = b.Description,

                    b.PlaceOfPublication,
                    b.Edition,
                    b.PublishYear,
                    b.TotalPages,
                    b.PhysicalDescription,
                    b.Language,
                    b.DeweyCode,
                    b.CallNumber,

                    Authors = b.BookAuthors
                        .Where(a => a.Author != null)
                        .Select(a => a.Author!.Name)
                        .OrderBy(n => n)
                        .ToList(),

                    Publishers = b.BookPublishers
                        .Where(p => p.Publisher != null)
                        .Select(p => p.Publisher!.Name)
                        .OrderBy(n => n)
                        .ToList(),

                    Categories = b.BookCategories
                        .Where(c => c.Category != null)
                        .Select(c => c.Category!.Name)
                        .OrderBy(n => n)
                        .ToList(),

                    Image = b.Image
                })
                .ToListAsync(cancellationToken);

            // Tạo mô tả và chuẩn hóa dữ liệu trả về
            var books = rows.Select(b =>
            {
                var desc = BookDescriptionBuilder.Build(
                    new BookDescriptionInput
                    {
                        Title = b.Title,
                        DocumentType = b.DocumentType,
                        Authors = b.Authors,
                        Publishers = b.Publishers,
                        Categories = b.Categories,
                        PlaceOfPublication = b.PlaceOfPublication,
                        Edition = b.Edition,
                        PublishYear = b.PublishYear,
                        TotalPages = b.TotalPages,
                        PhysicalDescription = b.PhysicalDescription,
                        Language = b.Language,
                        DeweyCode = b.DeweyCode,
                        CallNumber = b.CallNumber
                    });

                string? imageUrl = null;

                if (!string.IsNullOrWhiteSpace(b.Image))
                {
                    imageUrl =
                        Uri.TryCreate(
                            b.Image,
                            UriKind.Absolute,
                            out var absoluteUri) &&
                        (absoluteUri.Scheme == Uri.UriSchemeHttp ||
                         absoluteUri.Scheme == Uri.UriSchemeHttps)
                            ? b.Image
                            : baseUrl + (
                                b.Image.StartsWith("/")
                                    ? b.Image
                                    : "/" + b.Image);
                }

                return new
                {
                    b.Id,
                    b.Title,
                    b.Type,
                    b.DocumentType,

                    documentTypeName =
                        BookDescriptionBuilder.GetDocumentTypeLabel(
                            b.DocumentType),

                    b.Views,
                    b.Quantity,
                    b.Slug,
                    b.CreatedAt,

                    // Trạng thái PDF
                    hasPdfContent = b.HasPdfContent,

                    // Mô tả tự động
                    description = desc.Full,
                    descriptionShort = desc.Short,

                    // Tương thích frontend cũ
                    legacyDescription = b.LegacyDescription,

                    // Tác giả, nhà xuất bản, thể loại
                    author = b.Authors.Count > 0
                        ? string.Join(", ", b.Authors)
                        : null,

                    publisher = b.Publishers.Count > 0
                        ? string.Join(", ", b.Publishers)
                        : null,

                    category = b.Categories.Count > 0
                        ? string.Join(", ", b.Categories)
                        : null,

                    authors = b.Authors,
                    publishers = b.Publishers,
                    categories = b.Categories,

                    imageUrl
                };
            }).ToList();

            return Ok(new
            {
                currentPage = page,
                pageSize,
                totalItems,
                totalPages,
                books
            });
        }





        [HttpGet("{type}/{slug}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetByTypeAndSlug(
            string type,
            string slug,
            CancellationToken cancellationToken = default)
        {
            // ==========================================
            // 1. VALIDATE INPUT
            // ==========================================
            if (string.IsNullOrWhiteSpace(type) ||
                string.IsNullOrWhiteSpace(slug))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Loại tài liệu hoặc slug không hợp lệ."
                });
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            // ==========================================
            // 2. QUERY BOOK + BIBLIOGRAPHIC DATA + MARC21
            // ==========================================
            var b = await _context.Books
                .AsNoTracking()
                .AsSplitQuery()
                .Where(x =>
                    x.Type == type &&
                    x.Slug == slug &&
                    !x.IsDeleted)
                .Select(x => new
                {
                    // --------------------------------------
                    // IDENTITY
                    // --------------------------------------
                    x.Id,
                    x.Title,
                    x.Slug,
                    x.Type,
                    x.DocumentType,

                    // --------------------------------------
                    // BIBLIOGRAPHIC FIELDS
                    // --------------------------------------
                    x.Isbn,
                    x.Language,
                    x.ReleaseDate,
                    x.PublishYear,
                    x.PlaceOfPublication,
                    x.Edition,
                    x.DeweyCode,
                    x.CallNumber,
                    x.CutterNumber,
                    x.AccessionNumber,
                    x.Keywords,
                    x.TotalPages,
                    x.PhysicalDescription,

                    LegacyDescription = x.Description,
                    x.Summary,

                    // --------------------------------------
                    // SYSTEM DATA
                    // --------------------------------------
                    x.Quantity,
                    x.Views,
                    x.CreatedAt,
                    x.Image,

                    // --------------------------------------
                    // READING CONTENT
                    // --------------------------------------
                    x.IsPageLimitEnabled,
                    x.MaxReadablePages,

                    x.IsConcurrentReadLimitEnabled,
                    x.MaxConcurrentReaders,
                    x.ReadingDurationDays,

                    HasTextContent = x.Pages.Any(),

                    HasPdfContent =
                        !string.IsNullOrWhiteSpace(x.SourceFilePath) &&
                        x.SourceFileType != null &&
                        x.SourceFileType.ToLower() == "pdf",

                    // --------------------------------------
                    // RATINGS
                    // --------------------------------------
                    AverageRating = _context.BookRatings
                        .Where(r =>
                            r.BookId == x.Id &&
                            !r.IsDeleted &&
                            !r.IsHidden)
                        .Select(r => (decimal?)r.Rating)
                        .Average() ?? 0m,

                    RatingCount = _context.BookRatings
                        .Count(r =>
                            r.BookId == x.Id &&
                            !r.IsDeleted &&
                            !r.IsHidden),

                    // --------------------------------------
                    // AUTHORS
                    // --------------------------------------
                    Authors = x.BookAuthors
                        .Where(a => a.Author != null)
                        .Select(a => a.Author!.Name)
                        .Distinct()
                        .OrderBy(n => n)
                        .ToList(),

                    // --------------------------------------
                    // PUBLISHERS
                    // --------------------------------------
                    Publishers = x.BookPublishers
                        .Where(p => p.Publisher != null)
                        .Select(p => p.Publisher!.Name)
                        .Distinct()
                        .OrderBy(n => n)
                        .ToList(),

                    // --------------------------------------
                    // CATEGORIES
                    // --------------------------------------
                    Categories = x.BookCategories
                        .Where(c => c.Category != null)
                        .Select(c => c.Category!.Name)
                        .Distinct()
                        .OrderBy(n => n)
                        .ToList(),

                    // --------------------------------------
                    // SUBJECTS
                    // --------------------------------------
                    Subjects = x.BookSubjects
                        .Where(s => s.Subject != null)
                        .Select(s => s.Subject!.Name)
                        .Distinct()
                        .OrderBy(n => n)
                        .ToList(),

                    // --------------------------------------
                    // REAL MARC21 RECORDS
                    // --------------------------------------
                    Marc21 = x.MarcRecords
                        .OrderBy(m => m.SortOrder)
                        .ThenBy(m => m.Tag)
                        .Select(m => new
                        {
                            tag = m.Tag,
                            indicator1 = m.Indicator1 ?? "",
                            indicator2 = m.Indicator2 ?? "",
                            sortOrder = m.SortOrder,

                            fields = m.Subfields
                                .OrderBy(s => s.SortOrder)
                                .Select(s => new
                                {
                                    code = s.Code,
                                    value = s.Value,
                                    sortOrder = s.SortOrder
                                })
                                .ToList()
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            // ==========================================
            // 3. CHECK BOOK
            // ==========================================
            if (b == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            // ==========================================
            // 4. COUNT CONCURRENT READERS
            // ==========================================
            int? activeReaders = null;
            int? availableReadingSlots = null;

            if (b.IsConcurrentReadLimitEnabled)
            {
                activeReaders = await _context.BookReadingSlots
                    .AsNoTracking()
                    .CountAsync(
                        s => s.BookId == b.Id && s.IsOccupied,
                        cancellationToken);

                availableReadingSlots = Math.Max(
                    0,
                    (b.MaxConcurrentReaders ?? 0) - activeReaders.Value);
            }

            // ==========================================
            // 5. BUILD DESCRIPTION IN MEMORY
            // ==========================================
            var desc = BookDescriptionBuilder.Build(
                new BookDescriptionInput
                {
                    Title = b.Title,
                    DocumentType = b.DocumentType,

                    Authors = b.Authors,
                    Publishers = b.Publishers,
                    Categories = b.Categories,
                    Subjects = b.Subjects,

                    PlaceOfPublication = b.PlaceOfPublication,
                    Edition = b.Edition,
                    PublishYear = b.PublishYear,

                    TotalPages = b.TotalPages,
                    PhysicalDescription = b.PhysicalDescription,
                    Language = b.Language,

                    DeweyCode = b.DeweyCode,
                    CallNumber = b.CallNumber
                });

            // ==========================================
            // 6. NORMALIZE KEYWORDS
            // ==========================================
            var keywords = (b.Keywords ?? string.Empty)
                .Split(
                    new[] { ',', ';', '\n' },
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // ==========================================
            // 7. NORMALIZE IMAGE URL
            // ==========================================
            string? imageUrl = null;

            if (!string.IsNullOrWhiteSpace(b.Image))
            {
                if (Uri.TryCreate(
                        b.Image,
                        UriKind.Absolute,
                        out var absoluteUri) &&
                    (absoluteUri.Scheme == Uri.UriSchemeHttp ||
                     absoluteUri.Scheme == Uri.UriSchemeHttps))
                {
                    imageUrl = b.Image;
                }
                else
                {
                    var imagePath = b.Image.StartsWith("/")
                        ? b.Image
                        : "/" + b.Image;

                    imageUrl = baseUrl + imagePath;
                }
            }

            // ==========================================
            // 8. STRUCTURED BIBLIOGRAPHIC DATA
            // ==========================================
            var bibliographic = new
            {
                isbn = b.Isbn,
                language = b.Language,
                releaseDate = b.ReleaseDate,
                publishYear = b.PublishYear,
                placeOfPublication = b.PlaceOfPublication,
                edition = b.Edition,
                documentType = b.DocumentType,

                totalPages = b.TotalPages,
                physicalDescription = b.PhysicalDescription,

                deweyCode = b.DeweyCode,
                callNumber = b.CallNumber,
                cutterNumber = b.CutterNumber,
                accessionNumber = b.AccessionNumber,

                authors = b.Authors,
                publishers = b.Publishers,
                categories = b.Categories,
                subjects = b.Subjects,
                keywords
            };

            // ==========================================
            // 9. RETURN DATA FOR FRONTEND
            // ==========================================
            return Ok(new
            {
                success = true,

                // --------------------------------------
                // IDENTITY
                // --------------------------------------
                b.Id,
                b.Title,
                b.Slug,
                b.Type,
                b.DocumentType,

                documentTypeName =
                    BookDescriptionBuilder.GetDocumentTypeLabel(
                        b.DocumentType),

                // --------------------------------------
                // AUTO-GENERATED DESCRIPTION
                // --------------------------------------
                description = desc.Full,
                descriptionShort = desc.Short,

                legacyDescription = b.LegacyDescription,
                summary = b.Summary,

                // --------------------------------------
                // STRUCTURED DATA
                // --------------------------------------
                bibliographic,

                // --------------------------------------
                // AUTHORS / PUBLISHERS / CATEGORIES / SUBJECTS
                // --------------------------------------
                authors = b.Authors,
                publishers = b.Publishers,
                categories = b.Categories,
                subjects = b.Subjects,
                keywords,

                // --------------------------------------
                // BACKWARD COMPATIBILITY
                // --------------------------------------
                author = b.Authors.Count > 0
                    ? string.Join(", ", b.Authors)
                    : null,

                publisher = b.Publishers.Count > 0
                    ? string.Join(", ", b.Publishers)
                    : null,

                category = b.Categories.Count > 0
                    ? string.Join(", ", b.Categories)
                    : null,

                // --------------------------------------
                // MARC21 DATA FROM DATABASE
                // --------------------------------------
                marc21 = b.Marc21,

                // --------------------------------------
                // ROOT-LEVEL BIBLIOGRAPHIC FIELDS
                // --------------------------------------
                b.Isbn,
                b.Language,
                b.ReleaseDate,
                b.PublishYear,
                b.PlaceOfPublication,
                b.Edition,
                b.DeweyCode,
                b.CallNumber,
                b.CutterNumber,
                b.AccessionNumber,
                b.TotalPages,
                b.PhysicalDescription,

                // --------------------------------------
                // SYSTEM DATA
                // --------------------------------------
                b.Quantity,
                b.Views,
                b.CreatedAt,

                hasTextContent = b.HasTextContent,
                hasPdfContent = b.HasPdfContent,

                // --------------------------------------
                // PAGE LIMIT CONFIGURATION
                // --------------------------------------
                isPageLimitEnabled = b.IsPageLimitEnabled,

                maxReadablePages = b.IsPageLimitEnabled
                    ? b.MaxReadablePages
                    : null,

                // --------------------------------------
                // CONCURRENT READING CONFIGURATION
                // --------------------------------------
                isConcurrentReadLimitEnabled =
                    b.IsConcurrentReadLimitEnabled,

                maxConcurrentReaders =
                    b.IsConcurrentReadLimitEnabled
                        ? b.MaxConcurrentReaders
                        : null,

                readingDurationDays =
                    b.IsConcurrentReadLimitEnabled
                        ? b.ReadingDurationDays
                        : null,

                // --------------------------------------
                // CURRENT READING CAPACITY
                // --------------------------------------
                activeReaders,
                availableReadingSlots,

                // --------------------------------------
                // RATINGS
                // --------------------------------------
                averageRating = b.AverageRating,
                ratingCount = b.RatingCount,

                // --------------------------------------
                // IMAGE
                // --------------------------------------
                imageUrl
            });
        }




        // ==========================================
        // GET PAGES OF BOOK
        // ==========================================
        [HttpGet("{type}/{slug}/pages")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPagesByBook(
     string type,
     string slug,
     CancellationToken cancellationToken)
        {
            var book = await _context.Books
                .AsNoTracking()
                .FirstOrDefaultAsync(b =>
                    b.Type == type &&
                    b.Slug == slug &&
                    !b.IsDeleted,
                    cancellationToken);

            if (book == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            var isAuthenticated = User.Identity?.IsAuthenticated == true;
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            int? effectivePageLimit = null;

            // Người đã đăng nhập phải có phiên đọc hợp lệ.
            if (isAuthenticated)
            {
                if (string.IsNullOrWhiteSpace(userId))
                    return Unauthorized(new
                    {
                        success = false,
                        message = "Không xác định được tài khoản đăng nhập."
                    });

                // Xử lý các phiên đọc hết hạn trước khi kiểm tra quyền đọc.
                await _expireService.HandleExpireAsync();

                var readingSession = await _context.UserBookReads
                    .AsNoTracking()
                    .Where(r =>
                        r.UserId == userId &&
                        r.BookId == book.Id &&
                        r.IsReading &&
                        r.EndedAt == null)
                    .Select(r => new
                    {
                        r.Id,
                        r.ReadingFormat
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (readingSession == null)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        code = "READING_SESSION_NOT_ACTIVE",
                        message = "Bạn chưa bắt đầu phiên đọc tài liệu này hoặc phiên đọc đã hết hạn. Vui lòng bấm Đọc ngay để bắt đầu."
                    });
                }

                if (!string.Equals(
                        readingSession.ReadingFormat,
                        "text",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        message = "Phiên đọc hiện tại không phải phiên đọc nội dung văn bản."
                    });
                }

                // Nếu sách bật giới hạn người đọc đồng thời,
                // phải xác nhận slot thuộc đúng phiên đọc.
                if (book.IsConcurrentReadLimitEnabled)
                {
                    var hasValidSlot = await _context.BookReadingSlots
                        .AsNoTracking()
                        .AnyAsync(s =>
                            s.BookId == book.Id &&
                            s.IsOccupied &&
                            (
                                s.UserBookReadId == readingSession.Id ||
                                (
                                    s.UserBookReadId == null &&
                                    s.UserId == userId
                                )
                            ),
                            cancellationToken);

                    if (!hasValidSlot)
                    {
                        return StatusCode(StatusCodes.Status403Forbidden, new
                        {
                            success = false,
                            code = "READING_SLOT_NOT_ACTIVE",
                            message = "Phiên đọc không còn giữ lượt đọc hợp lệ. Vui lòng bắt đầu lại."
                        });
                    }
                }
            }

            // Khách chưa đăng nhập: chỉ xem trước tối đa 5 trang.
            if (!isAuthenticated)
            {
                effectivePageLimit = AnonymousPreviewPageLimit;

                // Nếu sách có giới hạn riêng thấp hơn 5 trang thì áp dụng giới hạn đó.
                if (book.IsPageLimitEnabled)
                {
                    effectivePageLimit = Math.Min(
                        effectivePageLimit.Value,
                        Math.Max(1, book.MaxReadablePages ?? 1));
                }

                Response.Headers["X-Reading-Preview"] = "true";
                Response.Headers["X-Preview-Max-Pages"] =
                    effectivePageLimit.Value.ToString();

                Response.Headers["X-Login-Required"] = "true";
            }
            // Người đã đăng nhập: áp dụng giới hạn trang của sách nếu được bật.
            else if (book.IsPageLimitEnabled)
            {
                effectivePageLimit = Math.Max(
                    1,
                    book.MaxReadablePages ?? 1);

                Response.Headers["X-Reading-Preview"] = "false";
                Response.Headers["X-Page-Limit-Enabled"] = "true";
                Response.Headers["X-Max-Readable-Pages"] =
                    effectivePageLimit.Value.ToString();
            }
            else
            {
                Response.Headers["X-Reading-Preview"] = "false";
                Response.Headers["X-Page-Limit-Enabled"] = "false";
            }

            var pagesQuery = _context.Pages
                .AsNoTracking()
                .Where(p => p.BookId == book.Id)
                .OrderBy(p => p.PageNumber);

            if (effectivePageLimit.HasValue)
            {
                pagesQuery = pagesQuery
                    .Take(effectivePageLimit.Value)
                    .OrderBy(p => p.PageNumber);
            }

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var pages = await pagesQuery
                .Select(p => new
                {
                    p.Id,
                    p.PageNumber,
                    Content = p.Content ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            var result = pages.Select(p => new
            {
                p.Id,
                p.PageNumber,
                Content = p.Content.Replace(
                    "src=\"/uploads/",
                    $"src=\"{baseUrl}/uploads/")
            }).ToList();

            return Ok(result);
        }



        // ==========================================
        // GET PAGED CONTENT OF BOOK
        // Tải nội dung sách theo từng nhóm trang
        // ==========================================
        [HttpGet("{type}/{slug}/pages/paged")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPagedPagesByBook(
            string type,
            string slug,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 15,
            CancellationToken cancellationToken = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 20);

            // 1. Lấy thông tin sách.
            var book = await _context.Books
                .AsNoTracking()
                .FirstOrDefaultAsync(b =>
                    b.Type == type &&
                    b.Slug == slug &&
                    !b.IsDeleted,
                    cancellationToken);

            if (book == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            var isAuthenticated = User.Identity?.IsAuthenticated == true;
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            int? effectivePageLimit = null;

            // 2. Kiểm tra phiên đọc đối với người đã đăng nhập.
            if (isAuthenticated)
            {
                if (string.IsNullOrWhiteSpace(userId))
                {
                    return Unauthorized(new
                    {
                        success = false,
                        message = "Không xác định được tài khoản đăng nhập."
                    });
                }

                await _expireService.HandleExpireAsync();

                var readingSession = await _context.UserBookReads
                    .AsNoTracking()
                    .Where(r =>
                        r.UserId == userId &&
                        r.BookId == book.Id &&
                        r.IsReading &&
                        r.EndedAt == null)
                    .Select(r => new
                    {
                        r.Id,
                        r.ReadingFormat
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (readingSession == null)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        code = "READING_SESSION_NOT_ACTIVE",
                        message = "Bạn chưa bắt đầu phiên đọc tài liệu này hoặc phiên đọc đã hết hạn. Vui lòng bấm Đọc ngay để bắt đầu."
                    });
                }

                if (!string.Equals(
                        readingSession.ReadingFormat,
                        "text",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        message = "Phiên đọc hiện tại không phải phiên đọc nội dung văn bản."
                    });
                }

                // Kiểm tra slot nếu sách bật giới hạn người đọc đồng thời.
                if (book.IsConcurrentReadLimitEnabled)
                {
                    var hasValidSlot = await _context.BookReadingSlots
                        .AsNoTracking()
                        .AnyAsync(s =>
                            s.BookId == book.Id &&
                            s.IsOccupied &&
                            (
                                s.UserBookReadId == readingSession.Id ||
                                (
                                    s.UserBookReadId == null &&
                                    s.UserId == userId
                                )
                            ),
                            cancellationToken);

                    if (!hasValidSlot)
                    {
                        return StatusCode(StatusCodes.Status403Forbidden, new
                        {
                            success = false,
                            code = "READING_SLOT_NOT_ACTIVE",
                            message = "Phiên đọc không còn giữ lượt đọc hợp lệ. Vui lòng bắt đầu lại."
                        });
                    }
                }
            }

            // 3. Áp dụng giới hạn trang.
            if (!isAuthenticated)
            {
                effectivePageLimit = AnonymousPreviewPageLimit;

                if (book.IsPageLimitEnabled)
                {
                    effectivePageLimit = Math.Min(
                        effectivePageLimit.Value,
                        Math.Max(1, book.MaxReadablePages ?? 1));
                }

                Response.Headers["X-Reading-Preview"] = "true";
                Response.Headers["X-Preview-Max-Pages"] =
                    effectivePageLimit.Value.ToString();
                Response.Headers["X-Login-Required"] = "true";
            }
            else if (book.IsPageLimitEnabled)
            {
                effectivePageLimit = Math.Max(
                    1,
                    book.MaxReadablePages ?? 1);

                Response.Headers["X-Reading-Preview"] = "false";
                Response.Headers["X-Page-Limit-Enabled"] = "true";
                Response.Headers["X-Max-Readable-Pages"] =
                    effectivePageLimit.Value.ToString();
            }
            else
            {
                Response.Headers["X-Reading-Preview"] = "false";
                Response.Headers["X-Page-Limit-Enabled"] = "false";
            }

            // 4. Đếm tổng số trang được phép đọc.
            var pagesQuery = _context.Pages
                .AsNoTracking()
                .Where(p => p.BookId == book.Id);

            var totalItems = await pagesQuery.CountAsync(cancellationToken);

            var totalReadablePages = effectivePageLimit.HasValue
                ? Math.Min(totalItems, effectivePageLimit.Value)
                : totalItems;

            var totalPages = (int)Math.Ceiling(
                totalReadablePages / (double)pageSize);

            // 5. Không cho truy cập vượt phạm vi trang được phép.
            if (page > totalPages && totalPages > 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Trang yêu cầu vượt quá phạm vi tài liệu được phép đọc.",
                    totalItems = totalReadablePages,
                    totalPages
                });
            }

            // 6. Chỉ truy vấn đúng nhóm trang cần tải.
            var query = pagesQuery
                .OrderBy(p => p.PageNumber);

            if (effectivePageLimit.HasValue)
            {
                query = (IOrderedQueryable<ThuVienDienTuApi.Models.Page>)query;
            }

            var pages = await query
                .Take(totalReadablePages)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(p => new
                {
                    p.Id,
                    p.PageNumber,
                    Content = p.Content ?? string.Empty
                })
                .ToListAsync(cancellationToken);

            // 7. Chuẩn hóa URL hình ảnh trong nội dung.
            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var items = pages.Select(p => new
            {
                p.Id,
                p.PageNumber,
                Content = p.Content.Replace(
                    "src=\"/uploads/",
                    $"src=\"{baseUrl}/uploads/")
            }).ToList();

            // 8. Trả dữ liệu phân trang.
            return Ok(new
            {
                success = true,
                page,
                pageSize,
                totalItems = totalReadablePages,
                totalPages,
                isPreview = !isAuthenticated,
                maxReadablePages = effectivePageLimit,
                hasNextPage = page < totalPages,
                hasPreviousPage = page > 1,
                items
            });
        }


        // ==========================================
        // GET PDF FILE OF BOOK
        // ==========================================
        [HttpGet("{id}/pdf")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPdf(
    string id,
    CancellationToken cancellationToken)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var isAuthenticated = User.Identity?.IsAuthenticated == true;

            // 1. Lấy thông tin tài liệu.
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
                    x.SourceFileType,
                    x.IsPageLimitEnabled,
                    x.MaxReadablePages,
                    x.IsConcurrentReadLimitEnabled
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (book == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            // 2. Kiểm tra tài liệu có PDF không.
            if (string.IsNullOrWhiteSpace(book.SourceFilePath) ||
                !string.Equals(
                    book.SourceFileType,
                    "pdf",
                    StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new
                {
                    success = false,
                    message = "Tài liệu này không có file PDF."
                });
            }

            // 3. Kiểm tra phiên đọc của tài khoản.
            if (isAuthenticated)
            {
                if (string.IsNullOrWhiteSpace(userId))
                    return Unauthorized(new
                    {
                        success = false,
                        message = "Không xác định được tài khoản đăng nhập."
                    });

                // Xử lý phiên đọc hết hạn.
                await _expireService.HandleExpireAsync();

                var readingSession = await _context.UserBookReads
                    .AsNoTracking()
                    .Where(x =>
                        x.UserId == userId &&
                        x.BookId == id &&
                        x.IsReading &&
                        x.EndedAt == null)
                    .Select(x => new
                    {
                        x.Id,
                        x.ReadingFormat
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (readingSession == null)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        code = "READING_SESSION_NOT_ACTIVE",
                        message = "Bạn chưa bắt đầu phiên đọc tài liệu này hoặc phiên đọc đã hết hạn. Vui lòng bấm Đọc PDF để bắt đầu."
                    });
                }

                if (!string.Equals(
                        readingSession.ReadingFormat,
                        "pdf",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        message = "Phiên đọc hiện tại không phải phiên đọc PDF."
                    });
                }

                // Nếu sách bật giới hạn người đọc đồng thời,
                // phải có slot hợp lệ thuộc phiên đọc hiện tại.
                if (book.IsConcurrentReadLimitEnabled)
                {
                    var hasValidSlot = await _context.BookReadingSlots
                        .AsNoTracking()
                        .AnyAsync(s =>
                            s.BookId == id &&
                            s.IsOccupied &&
                            (
                                s.UserBookReadId == readingSession.Id ||
                                (
                                    s.UserBookReadId == null &&
                                    s.UserId == userId
                                )
                            ),
                            cancellationToken);

                    if (!hasValidSlot)
                    {
                        return StatusCode(StatusCodes.Status403Forbidden, new
                        {
                            success = false,
                            code = "READING_SLOT_NOT_ACTIVE",
                            message = "Phiên đọc không còn giữ lượt đọc hợp lệ. Vui lòng bắt đầu lại."
                        });
                    }
                }
            }
            else
            {
                // Khách chỉ được xem PDF xem trước.
                Response.Headers["X-Reading-Preview"] = "true";
                Response.Headers["X-Preview-Max-Pages"] =
                    AnonymousPreviewPageLimit.ToString();

                Response.Headers["X-Login-Required"] = "true";
            }

            // 4. Chuẩn hóa đường dẫn file.
            string relativePath = book.SourceFilePath
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar)
                .TrimStart(Path.DirectorySeparatorChar);

            string fullPath = Path.GetFullPath(
                Path.Combine(
                    _env.ContentRootPath,
                    relativePath));

            // 5. Chỉ cho phép file nằm trong Storage/Books/{bookId}.
            string allowedFolder = Path.GetFullPath(
                Path.Combine(
                    _env.ContentRootPath,
                    "Storage",
                    "Books",
                    book.Id));

            string allowedPrefix =
                allowedFolder.TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!fullPath.StartsWith(
                    allowedPrefix,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Đường dẫn file PDF không hợp lệ."
                });
            }

            // 6. Kiểm tra file vật lý.
            if (!System.IO.File.Exists(fullPath))
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy file PDF trên hệ thống."
                });
            }

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            // 7. Xác định số trang được phép đọc.
            int? effectivePageLimit = null;

            if (!isAuthenticated)
            {
                effectivePageLimit = AnonymousPreviewPageLimit;

                if (book.IsPageLimitEnabled)
                {
                    effectivePageLimit = Math.Min(
                        effectivePageLimit.Value,
                        Math.Max(1, book.MaxReadablePages ?? 1));
                }
            }
            else if (book.IsPageLimitEnabled)
            {
                effectivePageLimit = Math.Max(
                    1,
                    book.MaxReadablePages ?? 1);
            }

            // 8. Nếu có giới hạn: tạo PDF mới chỉ chứa số trang được phép.
            if (effectivePageLimit.HasValue)
            {
                await using var inputStream = new FileStream(
                    fullPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize: 64 * 1024,
                    useAsync: true);

                using var outputStream = new MemoryStream();

                using (var sourcePdf = new PdfDocument(
                           new PdfReader(inputStream)))
                using (var limitedPdf = new PdfDocument(
                           new PdfWriter(outputStream)))
                {
                    var pageCount = sourcePdf.GetNumberOfPages();

                    var pagesToCopy = Math.Min(
                        effectivePageLimit.Value,
                        pageCount);

                    if (pagesToCopy > 0)
                    {
                        sourcePdf.CopyPagesTo(
                            1,
                            pagesToCopy,
                            limitedPdf);
                    }
                }

                Response.Headers["X-Preview-Max-Pages"] =
                    effectivePageLimit.Value.ToString();

                return File(
                    outputStream.ToArray(),
                    "application/pdf",
                    enableRangeProcessing: false);
            }

            // 9. Không giới hạn: trả PDF gốc cho người đã đăng nhập.
            var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 64 * 1024,
                useAsync: true);

            return File(
                stream,
                "application/pdf",
                enableRangeProcessing: true);
        }



        // ==========================================
        // DOWNLOAD PDF FILE
        // Chỉ tải PDF không bật giới hạn đọc
        // ==========================================

        [HttpGet("{id}/pdf/download")]
        public async Task<IActionResult> DownloadPdf(
            string id,
            CancellationToken cancellationToken)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Vui lòng đăng nhập để tải tài liệu."
                });
            }

            // 1. Lấy thông tin tài liệu
            var book = await _context.Books
                .AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.SourceFilePath,
                    x.SourceFileType,
                    x.IsConcurrentReadLimitEnabled,
                    x.IsPageLimitEnabled
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (book == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            // 2. Kiểm tra file PDF
            if (string.IsNullOrWhiteSpace(book.SourceFilePath) ||
                !string.Equals(
                    book.SourceFileType,
                    "pdf",
                    StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new
                {
                    success = false,
                    message = "Tài liệu này không có file PDF."
                });
            }

            // 3. Không cho tải tài liệu bị giới hạn
            if (book.IsConcurrentReadLimitEnabled)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    success = false,
                    code = "PDF_DOWNLOAD_RESTRICTED",
                    message = "Tài liệu đang bật giới hạn người đọc đồng thời nên không được phép tải."
                });
            }

            if (book.IsPageLimitEnabled)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    success = false,
                    code = "PDF_PAGE_LIMIT_ENABLED",
                    message = "Tài liệu đang bật giới hạn số trang đọc nên không được phép tải file PDF gốc."
                });
            }

            // 4. Chuẩn hóa đường dẫn file
            string relativePath = book.SourceFilePath
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar)
                .TrimStart(Path.DirectorySeparatorChar);

            string fullPath = Path.GetFullPath(
                Path.Combine(
                    _env.ContentRootPath,
                    relativePath));

            // 5. Chỉ cho phép file thuộc thư mục của tài liệu
            string allowedFolder = Path.GetFullPath(
                Path.Combine(
                    _env.ContentRootPath,
                    "Storage",
                    "Books",
                    book.Id));

            string allowedPrefix =
                allowedFolder.TrimEnd(Path.DirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!fullPath.StartsWith(
                allowedPrefix,
                StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning(
                    "Từ chối tải PDF do đường dẫn không hợp lệ. BookId: {BookId}",
                    book.Id);

                return BadRequest(new
                {
                    success = false,
                    message = "Đường dẫn file PDF không hợp lệ."
                });
            }

            // 6. Kiểm tra file tồn tại
            if (!System.IO.File.Exists(fullPath))
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy file PDF trên hệ thống."
                });
            }

            // 7. Tạo tên file tải xuống an toàn
            var invalidChars = Path.GetInvalidFileNameChars();

            var safeTitle = new string(
                (book.Title ?? "Tai-lieu")
                    .Where(c => !invalidChars.Contains(c))
                    .ToArray())
                .Trim();

            if (string.IsNullOrWhiteSpace(safeTitle))
                safeTitle = "Tai-lieu";

            var downloadName = safeTitle + ".pdf";

            // 8. Ghi nhận header và trả file
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            _logger.LogInformation(
                "Tài khoản {UserId} tải tài liệu PDF {BookId}",
                userId,
                book.Id);

            var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 64 * 1024,
                useAsync: true);

            return File(
                stream,
                "application/pdf",
                downloadName,
                enableRangeProcessing: true);
        }



        // ==========================================
        // GET READING STATUS + AUTO RETURN
        // ==========================================
        [HttpGet("{id}/status")]
        public async Task<IActionResult> GetReadingStatus(string id)
        {
            // =====================================
            // 1. XỬ LÝ HẾT HẠN
            // =====================================

            await _expireService.HandleExpireAsync();

            // =====================================
            // 2. LẤY USER
            // =====================================

            var userId =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (userId == null)
                return Unauthorized();

            // =====================================
            // 3. LẤY PHIÊN ĐỌC
            // =====================================

            var record = await _context.UserBookReads
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.UserId == userId &&
                    r.BookId == id);

            // =====================================
            // 4. KIỂM TRA RENT
            // =====================================

            var rental = await _context.BookRentals
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.UserId == userId &&
                    r.BookId == id &&
                    r.IsActive &&
                    r.ExpireDate > DateTime.UtcNow);

            // =====================================
            // 5. KIỂM TRA BORROW
            // =====================================

            var borrow = await _context.BookBorrows
                .AsNoTracking()
                .FirstOrDefaultAsync(b =>
                    b.UserId == userId &&
                    b.BookId == id &&
                    b.Status == BorrowStatus.Borrowed);

            // =====================================
            // 6. TRẢ TRẠNG THÁI
            // =====================================

            return Ok(new
            {
                // Phiên đọc
                isReading = record?.IsReading ?? false,

                // Đã đọc xong
                isFinished = record?.IsFinished ?? false,

                // Trang đọc cuối cùng
                lastPage = record?.LastPage ?? 1,

                // Vị trí scroll của Text
                scrollOffset = record?.ScrollOffset ?? 0,

                // Định dạng phiên đọc:
                // "text" hoặc "pdf"
                readingFormat =
                    record?.ReadingFormat ?? null,

                // Borrow
                isBorrowed = borrow != null,

                borrowExpireDate = borrow?.DueDate,

                // Rent
                isRented = rental != null,

                // Ưu tiên Borrow → Rent → null
                expiredAt =
                    borrow?.DueDate
                    ?? rental?.ExpireDate
            });
        }

        // ==========================================
        // START / CONTINUE READING
        // ==========================================


        [HttpPost("{id}/read")]
        public async Task<IActionResult> ReadBook(
            string id,
            [FromBody] StartReadingDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            // 1. Kiểm tra định dạng đọc.
            var format = (dto?.Format ?? "text")
                .Trim()
                .ToLowerInvariant();

            if (format != "text" && format != "pdf")
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Định dạng đọc không hợp lệ. Chỉ hỗ trợ text hoặc pdf."
                });
            }

            // 2. Xử lý các phiên đọc hết hạn.
            await _expireService.HandleExpireAsync();

            // 3. Transaction để tránh hai request cùng chiếm một slot.
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);

            // 4. Lấy sách.
            var book = await _context.Books
                .FirstOrDefaultAsync(b =>
                    b.Id == id &&
                    !b.IsDeleted);

            if (book == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            var now = DateTime.UtcNow;

            // 5. Lấy phiên đọc hiện tại của tài khoản.
            var record = await _context.UserBookReads
                .FirstOrDefaultAsync(r =>
                    r.UserId == userId &&
                    r.BookId == id);

            /*
             * CẤU HÌNH GIỚI HẠN ĐỌC RIÊNG THEO SÁCH
             *
             * Nếu bật:
             * - MaxConcurrentReaders phải hợp lệ.
             * - Số slot đã tạo phải đúng bằng MaxConcurrentReaders.
             * - Người đọc phải chiếm một slot.
             *
             * Nếu tắt:
             * - Không yêu cầu slot.
             * - Không giới hạn số người đọc.
             */

            bool limitEnabled = book.IsConcurrentReadLimitEnabled;
            int maxReadersPerBook = book.MaxConcurrentReaders ?? 0;

            if (limitEnabled && maxReadersPerBook < 1)
            {
                return StatusCode(StatusCodes.Status409Conflict, new
                {
                    success = false,
                    code = "BOOK_READING_CONFIG_INVALID",
                    message = "Sách đang bật giới hạn người đọc nhưng chưa cấu hình số người đọc tối đa hợp lệ."
                });
            }

            if (limitEnabled)
            {
                var totalSlots = await _context.BookReadingSlots
                    .CountAsync(s => s.BookId == id);

                if (totalSlots != maxReadersPerBook)
                {
                    return StatusCode(StatusCodes.Status409Conflict, new
                    {
                        success = false,
                        code = "BOOK_READING_SLOTS_NOT_CONFIGURED",
                        maxReadersPerBook,
                        totalSlots,
                        message = $"Số slot của tài liệu chưa khớp cấu hình. Cần {maxReadersPerBook} slot nhưng hiện có {totalSlots} slot."
                    });
                }
            }

            /*
             * 6. TIẾP TỤC PHIÊN ĐỌC ĐANG HOẠT ĐỘNG
             *
             * Không tạo phiên mới.
             * Không tăng lượt xem.
             * Không đổi ReadingFormat.
             */

            if (record != null && record.IsReading)
            {
                if (limitEnabled)
                {
                    // Tìm slot đã gắn với phiên đọc.
                    var slot = await _context.BookReadingSlots
                        .FirstOrDefaultAsync(s =>
                            s.BookId == id &&
                            (
                                s.UserBookReadId == record.Id ||
                                (
                                    s.UserBookReadId == null &&
                                    s.IsOccupied &&
                                    s.UserId == userId
                                )
                            ));

                    // Phiên cũ chưa có slot: thử cấp slot trống.
                    if (slot == null)
                    {
                        slot = await _context.BookReadingSlots
                            .Where(s =>
                                s.BookId == id &&
                                !s.IsOccupied &&
                                s.UserBookReadId == null)
                            .OrderBy(s => s.Id)
                            .FirstOrDefaultAsync();

                        if (slot == null)
                        {
                            var activeReaders = await _context.BookReadingSlots
                                .CountAsync(s =>
                                    s.BookId == id &&
                                    s.IsOccupied);

                            return StatusCode(StatusCodes.Status409Conflict, new
                            {
                                success = false,
                                code = "BOOK_READER_LIMIT_REACHED",
                                activeReaders,
                                maxReadersPerBook,
                                message = "Không còn lượt đọc trống cho tài liệu này. Vui lòng quay lại sau."
                            });
                        }
                    }

                    // Gắn slot với đúng phiên đọc.
                    slot.IsOccupied = true;
                    slot.UserBookReadId = record.Id;
                    slot.UserId = userId;
                    slot.AssignedAt ??= now;
                    slot.ReleasedAt = null;
                    slot.UpdatedAt = now;
                }
                else
                {
                    // Nếu sách vừa được tắt giới hạn,
                    // giải phóng slot cũ của phiên này nếu có.
                    var oldSlot = await _context.BookReadingSlots
                        .FirstOrDefaultAsync(s =>
                            s.BookId == id &&
                            (
                                s.UserBookReadId == record.Id ||
                                (
                                    s.UserBookReadId == null &&
                                    s.IsOccupied &&
                                    s.UserId == userId
                                )
                            ));

                    if (oldSlot != null)
                    {
                        oldSlot.IsOccupied = false;
                        oldSlot.UserBookReadId = null;
                        oldSlot.UserId = null;
                        oldSlot.ReleasedAt = now;
                        oldSlot.UpdatedAt = now;
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    message = "Tiếp tục đọc",
                    lastPage = record.LastPage,
                    readingFormat = record.ReadingFormat
                });
            }

            /*
             * 7. CHUẨN BỊ SLOT CHO PHIÊN MỚI
             *
             * Áp dụng cho:
             * - Người đọc lần đầu.
             * - Người đọc bắt đầu lại sau khi đã kết thúc.
             */

            BookReadingSlot? assignedSlot = null;

            if (limitEnabled)
            {
                // Nếu phiên cũ còn giữ liên kết slot,
                // ưu tiên tái sử dụng chính slot đó.
                if (record != null)
                {
                    assignedSlot = await _context.BookReadingSlots
                        .FirstOrDefaultAsync(s =>
                            s.BookId == id &&
                            (
                                s.UserBookReadId == record.Id ||
                                (
                                    s.UserBookReadId == null &&
                                    s.UserId == userId
                                )
                            ));
                }

                // Nếu không có slot cũ thì lấy slot trống.
                // Chỉ lấy slot chưa bị chiếm và không còn liên kết phiên cũ.
                if (assignedSlot == null)
                {
                    assignedSlot = await _context.BookReadingSlots
                        .Where(s =>
                            s.BookId == id &&
                            !s.IsOccupied &&
                            s.UserBookReadId == null)
                        .OrderBy(s => s.Id)
                        .FirstOrDefaultAsync();
                }

                if (assignedSlot == null)
                {
                    var activeReaders = await _context.BookReadingSlots
                        .CountAsync(s =>
                            s.BookId == id &&
                            s.IsOccupied);

                    return StatusCode(StatusCodes.Status409Conflict, new
                    {
                        success = false,
                        code = "BOOK_READER_LIMIT_REACHED",
                        activeReaders,
                        maxReadersPerBook,
                        message = $"Tài liệu hiện đã đạt giới hạn {maxReadersPerBook} người đọc đồng thời. Vui lòng quay lại sau."
                    });
                }
            }

            /*
             * 8. TẠO HOẶC CẬP NHẬT PHIÊN ĐỌC
             */

            bool isNewRecord = record == null;

            bool previousFinishedState = record?.IsFinished ?? false;
            string? previousReadingFormat = record?.ReadingFormat;

            if (record == null)
            {
                record = new UserBookRead
                {
                    UserId = userId,
                    BookId = id,
                    LastPage = 1,
                    ScrollOffset = 0,
                    IsReading = true,
                    IsFinished = false,
                    StartedAt = now,
                    UpdatedAt = now,
                    EndedAt = null,
                    ReadingFormat = format
                };

                _context.UserBookReads.Add(record);
            }
            else
            {
                record.IsReading = true;
                record.IsFinished = false;
                record.StartedAt = now;
                record.UpdatedAt = now;
                record.EndedAt = null;

                // Chỉ đổi format khi bắt đầu lại phiên đã kết thúc.
                record.ReadingFormat = format;
            }

            // Tăng lượt xem khi bắt đầu một phiên mới.
            book.Views++;

            /*
             * 9. GẮN SLOT VỚI PHIÊN ĐỌC
             */

            if (assignedSlot != null)
            {
                assignedSlot.IsOccupied = true;
                assignedSlot.UserBookReadId = record.Id;
                assignedSlot.UserId = userId;
                assignedSlot.AssignedAt = now;
                assignedSlot.ReleasedAt = null;
                assignedSlot.UpdatedAt = now;
            }

            /*
             * 10. LƯU VÀ COMMIT
             */

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            /*
             * 11. GHI NHẬT KÝ SAU KHI COMMIT
             */

            await LogActivitySafelyAsync(CreateReadingActivity(
                action: "StartReading",
                userId: userId,
                bookId: book.Id,
                bookTitle: book.Title,
                description: isNewRecord
                    ? $"Bạn đọc bắt đầu đọc tài liệu \"{book.Title}\" bằng định dạng {format}."
                    : $"Bạn đọc bắt đầu đọc lại tài liệu \"{book.Title}\" bằng định dạng {format}.",
                oldValues: isNewRecord
                    ? null
                    : new
                    {
                        isReading = false,
                        isFinished = previousFinishedState,
                        readingFormat = previousReadingFormat
                    },
                newValues: new
                {
                    isReading = true,
                    isFinished = false,
                    readingFormat = format,
                    startedAt = now,
                    lastPage = record.LastPage,
                    slotId = assignedSlot?.Id
                }));

            return Ok(new
            {
                success = true,
                message = isNewRecord ? "Bắt đầu đọc" : "Bắt đầu đọc lại",
                lastPage = record.LastPage,
                readingFormat = record.ReadingFormat
            });
        }




        // ==========================================
        // FINISH / STOP READING
        // ==========================================

        [HttpPost("{id}/finish")]
        public async Task<IActionResult> FinishReading(
            string id,
            CancellationToken cancellationToken)
        {
            // 1. Lấy tài khoản.
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            // 2. Transaction.
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable,
                    cancellationToken);

            // 3. Tìm phiên đọc đang hoạt động.
            var record = await _context.UserBookReads
                .Include(r => r.Book)
                .FirstOrDefaultAsync(
                    r =>
                        r.UserId == userId &&
                        r.BookId == id &&
                        r.IsReading &&
                        r.EndedAt == null,
                    cancellationToken);

            if (record == null)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Không có phiên đọc đang hoạt động."
                });
            }

            var now = DateTime.UtcNow;

            // Lưu thông tin trước khi kết thúc để ghi nhật ký.
            var previousFormat = record.ReadingFormat;
            var previousLastPage = record.LastPage;
            var bookTitle = record.Book?.Title ?? id;

            // 4. Kết thúc phiên đọc.
            record.IsReading = false;
            record.IsFinished = true;
            record.EndedAt = now;
            record.UpdatedAt = now;

            // 5. Tìm slot chính xác thuộc phiên đọc này.
            // Ưu tiên UserBookReadId.
            // Chỉ fallback UserId + BookId nếu slot cũ chưa có ID phiên đọc.
            var slot = await _context.BookReadingSlots
                .FirstOrDefaultAsync(
                    s =>
                        s.BookId == id &&
                        (
                            s.UserBookReadId == record.Id ||
                            (
                                s.UserBookReadId == null &&
                                s.IsOccupied &&
                                s.UserId == userId
                            )
                        ),
                    cancellationToken);

            // 6. Giải phóng slot nếu có.
            if (slot != null)
            {
                slot.IsOccupied = false;
                slot.UserBookReadId = null;
                slot.UserId = null;
                slot.ReleasedAt = now;
                slot.UpdatedAt = now;
            }

            // Không thay đổi Book.Quantity.
            // Không xóa UserBookRead để giữ lịch sử đọc.

            // 7. Lưu và commit.
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            // 8. Ghi nhật ký sau khi commit.
            await LogActivitySafelyAsync(CreateReadingActivity(
                action: "FinishReading",
                userId: userId,
                bookId: record.BookId,
                bookTitle: bookTitle,
                description: $"Bạn đọc đã kết thúc phiên đọc tài liệu \"{bookTitle}\".",
                oldValues: new
                {
                    isReading = true,
                    isFinished = false,
                    readingFormat = previousFormat
                },
                newValues: new
                {
                    isReading = false,
                    isFinished = true,
                    readingFormat = previousFormat,
                    endedAt = now,
                    lastPage = previousLastPage,
                    releasedSlotId = slot?.Id
                }));

            return Ok(new
            {
                success = true,
                message = "Đã dừng đọc.",
                isReading = false,
                isFinished = true,
                releasedSlot = slot != null
            });
        }


        // ==========================================
        // SAVE READING PROGRESS
        // ==========================================
        [HttpPost("{id}/progress")]
        public async Task<IActionResult> UpdateProgress(
     string id,
     [FromBody] SaveProgressDto dto,
     CancellationToken cancellationToken)
        {
            // 1. Lấy tài khoản.
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Vui lòng đăng nhập."
                });
            }

            // 2. Kiểm tra BookId.
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "BookId không hợp lệ."
                });
            }

            // 3. Kiểm tra dữ liệu gửi lên.
            if (dto == null || dto.LastPage < 1)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Số trang không hợp lệ."
                });
            }

            // 4. Lấy cấu hình sách.
            var pageLimit = await _context.Books
                .AsNoTracking()
                .Where(b =>
                    b.Id == id &&
                    !b.IsDeleted)
                .Select(b => new
                {
                    b.IsPageLimitEnabled,
                    b.MaxReadablePages,
                    b.IsConcurrentReadLimitEnabled
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (pageLimit == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            // 5. Kiểm tra giới hạn trang.
            int? maxReadablePages = null;

            if (pageLimit.IsPageLimitEnabled)
            {
                maxReadablePages = Math.Max(
                    1,
                    pageLimit.MaxReadablePages ?? 1);

                if (dto.LastPage > maxReadablePages.Value)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message =
                            $"Tài liệu này chỉ cho phép đọc tối đa {maxReadablePages.Value} trang.",
                        maxReadablePages = maxReadablePages.Value
                    });
                }
            }

            // 6. Xử lý phiên đọc hết hạn trước khi lưu tiến độ.
            await _expireService.HandleExpireAsync();

            // 7. Chỉ lấy phiên đọc đang hoạt động.
            var record = await _context.UserBookReads
                .FirstOrDefaultAsync(
                    r =>
                        r.UserId == userId &&
                        r.BookId == id &&
                        r.IsReading &&
                        r.EndedAt == null,
                    cancellationToken);

            if (record == null)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    success = false,
                    code = "READING_SESSION_NOT_ACTIVE",
                    message = "Không có phiên đọc đang hoạt động hoặc phiên đọc đã hết hạn. Vui lòng bắt đầu đọc lại tài liệu."
                });
            }

            // 8. Nếu sách bật giới hạn người đọc đồng thời,
            // kiểm tra slot còn thuộc phiên đọc này.
            if (pageLimit.IsConcurrentReadLimitEnabled)
            {
                var hasValidSlot = await _context.BookReadingSlots
                    .AsNoTracking()
                    .AnyAsync(s =>
                        s.BookId == id &&
                        s.IsOccupied &&
                        (
                            s.UserBookReadId == record.Id ||
                            (
                                s.UserBookReadId == null &&
                                s.UserId == userId
                            )
                        ),
                        cancellationToken);

                if (!hasValidSlot)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new
                    {
                        success = false,
                        code = "READING_SLOT_NOT_ACTIVE",
                        message = "Phiên đọc không còn giữ lượt đọc hợp lệ. Vui lòng bắt đầu lại."
                    });
                }
            }

            // 9. Lưu đúng trang người dùng đang đọc.
            // Cho phép quay lại trang trước.
            record.LastPage = dto.LastPage;

            // 10. Lưu vị trí cuộn.
            record.ScrollOffset = Math.Max(0, dto.ScrollOffset);

            // 11. Cập nhật thời gian.
            record.UpdatedAt = DateTime.UtcNow;

            // 12. Lưu database.
            await _context.SaveChangesAsync(cancellationToken);

            // 13. Trả tiến độ thực tế đã lưu.
            return Ok(new
            {
                success = true,
                lastPage = record.LastPage,
                scrollOffset = record.ScrollOffset,
                isPageLimitEnabled = pageLimit.IsPageLimitEnabled,
                maxReadablePages = maxReadablePages
            });
        }

        // ==========================================
        // CONTINUE READING LIST
        // ==========================================

        [HttpGet("continue")]
        public async Task<IActionResult> GetContinueReading(
            CancellationToken cancellationToken = default)
        {
            // =====================================
            // 1. XỬ LÝ CÁC PHIÊN ĐÃ HẾT HẠN
            // =====================================

            await _expireService.HandleExpireAsync();

            // =====================================
            // 2. LẤY USER
            // =====================================

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            // =====================================
            // 3. BASE URL + THỜI GIAN HIỆN TẠI
            // =====================================

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var now = DateTime.UtcNow;

            // =====================================
            // 4. LẤY BORROW ĐANG ACTIVE
            // =====================================

            var activeBorrows = await _context.BookBorrows
                .AsNoTracking()
                .Where(b =>
                    b.UserId == userId &&
                    b.Status == BorrowStatus.Borrowed)
                .ToListAsync(cancellationToken);

            // =====================================
            // 5. LẤY RENT ĐANG ACTIVE
            // =====================================

            var activeRentals = await _context.BookRentals
                .AsNoTracking()
                .Where(r =>
                    r.UserId == userId &&
                    r.IsActive &&
                    r.ExpireDate > now)
                .ToListAsync(cancellationToken);

            // =====================================
            // 6. LẤY CÁC PHIÊN ĐỌC ĐANG ACTIVE
            // =====================================

            var records = await _context.UserBookReads
                .AsNoTracking()
                .Include(r => r.Book)
                .Where(r =>
                    r.UserId == userId &&
                    r.IsReading &&
                    r.EndedAt == null &&
                    r.Book != null &&
                    !r.Book.IsDeleted)
                .OrderByDescending(r =>
                    r.UpdatedAt != default(DateTime)
                        ? r.UpdatedAt
                        : r.StartedAt)
                .ToListAsync(cancellationToken);

            // =====================================
            // 7. TẠO DANH SÁCH
            // =====================================

            var list = records
                .Select(r =>
                {
                    var borrow = activeBorrows
                        .FirstOrDefault(x => x.BookId == r.BookId);

                    var rental = activeRentals
                        .FirstOrDefault(x => x.BookId == r.BookId);

                    var book = r.Book!;

                    // Kiểm tra cấu hình giới hạn đọc
                    var isConcurrentReadLimitEnabled =
                        book.IsConcurrentReadLimitEnabled;

                    int? readingDurationDays =
                        isConcurrentReadLimitEnabled &&
                        book.ReadingDurationDays > 0
                            ? book.ReadingDurationDays
                            : null;

                    // =====================================
                    // TÍNH THỜI ĐIỂM HẾT HẠN
                    // =====================================

                    DateTime? readingExpireDate = null;

                    // Chỉ tính thời hạn cho phiên đọc trực tuyến
                    // khi sách thực sự bật giới hạn người đọc.
                    if (borrow == null &&
                        rental == null &&
                        isConcurrentReadLimitEnabled &&
                        readingDurationDays.HasValue)
                    {
                        readingExpireDate = r.StartedAt.AddDays(
                            readingDurationDays.Value);
                    }

                    // Ưu tiên thời hạn mượn, thuê.
                    // Nếu không phải mượn/thuê thì dùng thời hạn đọc.
                    DateTime? expireDate =
                        borrow?.DueDate
                        ?? rental?.ExpireDate
                        ?? readingExpireDate;

                    // =====================================
                    // IMAGE URL
                    // =====================================

                    string? imageUrl = null;

                    if (!string.IsNullOrWhiteSpace(book.Image))
                    {
                        if (Uri.TryCreate(
                            book.Image,
                            UriKind.Absolute,
                            out var absoluteUri) &&
                            (absoluteUri.Scheme == Uri.UriSchemeHttp ||
                             absoluteUri.Scheme == Uri.UriSchemeHttps))
                        {
                            imageUrl = book.Image;
                        }
                        else
                        {
                            var imagePath = book.Image.StartsWith("/")
                                ? book.Image
                                : "/" + book.Image;

                            imageUrl = baseUrl + imagePath;
                        }
                    }

                    // =====================================
                    // RETURN ITEM
                    // =====================================

                    return new
                    {
                        // READING
                        bookId = r.BookId,
                        r.LastPage,
                        startedAt = r.StartedAt,
                        updatedAt = r.UpdatedAt,

                        readingFormat =
                            string.IsNullOrWhiteSpace(r.ReadingFormat)
                                ? "text"
                                : r.ReadingFormat,

                        // BOOK
                        title = book.Title,
                        type = book.Type,
                        slug = book.Slug,
                        imageUrl,

                        // BORROW
                        borrowId = borrow?.Id,
                        isBorrowed = borrow != null,

                        // RENT
                        isRented = rental != null,

                        // CONCURRENT READING CONFIGURATION
                        isConcurrentReadLimitEnabled,
                        readingDurationDays,

                        maxConcurrentReaders =
                            isConcurrentReadLimitEnabled
                                ? book.MaxConcurrentReaders
                                : null,

                        // EXPIRATION
                        expireDate
                    };
                })
                .ToList();

            // =====================================
            // 8. RETURN
            // =====================================

            return Ok(list);
        }



        // ==========================================
        // SEARCH
        // ==========================================
        [HttpGet("search")]
        [AllowAnonymous]
        public async Task<IActionResult> Search(
            [FromQuery] BookSearchRequest request,
            CancellationToken cancellationToken)
        {
            request ??= new BookSearchRequest();

            request.Page = Math.Max(1, request.Page);

            request.PageSize = Math.Clamp(request.PageSize, 1, 20);

            var result = await _bookSearchService.SearchAsync(
                request,
                cancellationToken);

            // =====================================================
            // Convert Image thành Absolute URL
            // =====================================================

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            foreach (var item in result.Items)
            {
                if (string.IsNullOrWhiteSpace(item.Image))
                {
                    item.Image = $"{baseUrl}/images/no-book.png";
                    continue;
                }

                // Đã là absolute URL thì giữ nguyên
                if (item.Image.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    item.Image.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Thêm dấu /
                if (!item.Image.StartsWith("/"))
                {
                    item.Image = "/" + item.Image;
                }

                item.Image = baseUrl + item.Image;
            }

            return Ok(result);
        }


        // TOP FAVORITES
        [HttpGet("top")]
        [AllowAnonymous]
        public async Task<IActionResult> GetTopFavoritesPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var favorites = await _context.Favorites
                .Include(f => f.Book)
                    .ThenInclude(b => b.Author)
                .AsNoTracking()
                .ToListAsync();

            var query = favorites
                .GroupBy(x => x.BookId)
                .Select(g => new
                {
                    Book = g.First().Book,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count);

            var totalItems = query.Count();

            var totalPages = (int)Math.Ceiling(
                totalItems / (double)pageSize);

            var books = query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Book.Id,
                    x.Book.Title,
                    x.Book.Type,
                    x.Book.Views,
                    x.Book.Quantity,
                    x.Book.Slug,

                    Author = x.Book.Author?.Name,

                    FavoriteCount = x.Count,

                    ImageUrl = x.Book.Image != null
                        ? baseUrl + x.Book.Image
                        : null
                })
                .ToList();

            return Ok(new
            {
                currentPage = page,
                pageSize,
                totalItems,
                totalPages,
                books
            });
        }

        // ==========================================
        // SEARCH OPTIONS
        // ==========================================
        [HttpGet("search/options")]
        [AllowAnonymous]
        public async Task<IActionResult> GetSearchOptions()
        {
            var categories = await _context.Categories
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id,
                    x.Name
                })
                .ToListAsync();

            var subjects = await _context.Subjects
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id,
                    x.Name
                })
                .ToListAsync();

            var authors = await _context.Authors
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id,
                    x.Name
                })
                .ToListAsync();

            var publishers = await _context.Publishers
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .Select(x => new
                {
                    x.Id,
                    x.Name
                })
                .ToListAsync();

            var languages = await _context.Books
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !string.IsNullOrWhiteSpace(x.Language))
                .Select(x => x.Language!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            var documentTypes = await _context.Books
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !string.IsNullOrWhiteSpace(x.DocumentType))
                .Select(x => x.DocumentType!)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            return Ok(new
            {
                categories,
                subjects,
                authors,
                publishers,
                languages,
                documentTypes
            });
        }



        // ==========================================
        // GET SIMILAR BOOKS
        // Gợi ý tài liệu tương đồng theo dữ liệu thư mục
        // Có phương án dự phòng khi tài liệu thiếu metadata
        // ==========================================
        [HttpGet("{id}/similar")]
        [AllowAnonymous]
        public async Task<IActionResult> GetSimilarBooks(
            string id,
            [FromQuery] int limit = 8,
            CancellationToken cancellationToken = default)
        {
            limit = Math.Clamp(limit, 1, 12);

            // 1. Lấy thông tin tài liệu hiện tại
            var current = await _context.Books
                .AsNoTracking()
                .Where(x => x.Id == id && !x.IsDeleted)
                .Select(x => new
                {
                    x.Id,
                    x.Type,
                    x.DocumentType,
                    x.DeweyCode,

                    Categories = x.BookCategories
                        .Where(c => c.Category != null)
                        .Select(c => c.Category!.Name)
                        .Distinct()
                        .ToList(),

                    Subjects = x.BookSubjects
                        .Where(s => s.Subject != null)
                        .Select(s => s.Subject!.Name)
                        .Distinct()
                        .ToList(),

                    Authors = x.BookAuthors
                        .Where(a => a.Author != null)
                        .Select(a => a.Author!.Name)
                        .Distinct()
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (current == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu."
                });
            }

            var categoryNames = current.Categories;
            var subjectNames = current.Subjects;
            var authorNames = current.Authors;

            var deweyPrefix = !string.IsNullOrWhiteSpace(current.DeweyCode)
                ? current.DeweyCode.Trim().Length >= 3
                    ? current.DeweyCode.Trim()[..3]
                    : current.DeweyCode.Trim()
                : null;

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            // 2. Tìm tài liệu ứng viên.
            // Ưu tiên trùng metadata; nếu thiếu metadata thì lấy cùng loại
            // hoặc cùng dạng tài liệu làm phương án dự phòng.
            var candidates = await _context.Books
                .AsNoTracking()
                .Where(x =>
                    x.Id != current.Id &&
                    !x.IsDeleted &&
                    (
                        // Trùng danh mục
                        x.BookCategories.Any(c =>
                            c.Category != null &&
                            categoryNames.Contains(c.Category.Name))

                        ||

                        // Trùng chủ đề
                        x.BookSubjects.Any(s =>
                            s.Subject != null &&
                            subjectNames.Contains(s.Subject.Name))

                        ||

                        // Trùng tác giả
                        x.BookAuthors.Any(a =>
                            a.Author != null &&
                            authorNames.Contains(a.Author.Name))

                        ||

                        // Cùng mã phân loại Dewey
                        (
                            deweyPrefix != null &&
                            x.DeweyCode != null &&
                            x.DeweyCode.StartsWith(deweyPrefix)
                        )

                        ||

                        // Dự phòng: cùng loại tài liệu
                        x.Type == current.Type

                        ||

                        // Dự phòng: cùng dạng tài liệu
                        (
                            current.DocumentType != null &&
                            x.DocumentType == current.DocumentType
                        )
                    ))
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.Type,
                    x.Slug,
                    x.Image,
                    x.Views,
                    x.DocumentType,
                    x.PublishYear,
                    x.DeweyCode,

                    Author = string.Join(", ",
                        x.BookAuthors
                            .Where(a => a.Author != null)
                            .Select(a => a.Author!.Name)),

                    Category = string.Join(", ",
                        x.BookCategories
                            .Where(c => c.Category != null)
                            .Select(c => c.Category!.Name)),

                    CategoryMatches = x.BookCategories.Count(c =>
                        c.Category != null &&
                        categoryNames.Contains(c.Category.Name)),

                    SubjectMatches = x.BookSubjects.Count(s =>
                        s.Subject != null &&
                        subjectNames.Contains(s.Subject!.Name)),

                    AuthorMatches = x.BookAuthors.Count(a =>
                        a.Author != null &&
                        authorNames.Contains(a.Author!.Name)),

                    SameDewey =
                        deweyPrefix != null &&
                        x.DeweyCode != null &&
                        x.DeweyCode.StartsWith(deweyPrefix),

                    SameType = x.Type == current.Type,

                    SameDocumentType =
                        current.DocumentType != null &&
                        x.DocumentType == current.DocumentType,

                    HasPdfContent =
                        !string.IsNullOrWhiteSpace(x.SourceFilePath) &&
                        x.SourceFileType != null &&
                        x.SourceFileType.ToLower() == "pdf"
                })
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.Type,
                    x.Slug,
                    x.Image,
                    x.Views,
                    x.DocumentType,
                    x.PublishYear,
                    x.Author,
                    x.Category,
                    x.HasPdfContent,

                    // Điểm tương đồng
                    SimilarityScore =
                        x.SubjectMatches * 5 +
                        x.CategoryMatches * 4 +
                        x.AuthorMatches * 3 +
                        (x.SameDewey ? 2 : 0) +
                        (x.SameDocumentType ? 2 : 0) +
                        (x.SameType ? 1 : 0)
                })
                .Where(x => x.SimilarityScore > 0)
                .OrderByDescending(x => x.SimilarityScore)
                .ThenByDescending(x => x.Views)
                .Take(limit)
                .ToListAsync(cancellationToken);

            // 3. Chuẩn hóa đường dẫn ảnh
            var books = candidates.Select(x =>
            {
                string? imageUrl = null;

                if (!string.IsNullOrWhiteSpace(x.Image))
                {
                    imageUrl =
                        Uri.TryCreate(
                            x.Image,
                            UriKind.Absolute,
                            out var uri) &&
                        (uri.Scheme == Uri.UriSchemeHttp ||
                         uri.Scheme == Uri.UriSchemeHttps)
                            ? x.Image
                            : baseUrl + (
                                x.Image.StartsWith("/")
                                    ? x.Image
                                    : "/" + x.Image);
                }

                return new
                {
                    x.Id,
                    x.Title,
                    x.Type,
                    x.Slug,
                    x.DocumentType,
                    x.PublishYear,
                    x.Author,
                    x.Category,
                    x.Views,
                    x.HasPdfContent,
                    x.SimilarityScore,
                    ImageUrl = imageUrl
                };
            }).ToList();

            // 4. Trả kết quả
            return Ok(new
            {
                success = true,
                totalItems = books.Count,
                books
            });
        }


    }
}
