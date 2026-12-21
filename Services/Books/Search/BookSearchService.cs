using System.Linq;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Search;

namespace ThuVienDienTuApi.Services.Books.Search;

/// <summary>
/// Service tìm kiếm tài liệu thư viện.
/// 
/// Thiết kế:
/// - EF Core IQueryable để database thực hiện filtering.
/// - Không Include navigation trong query search.
/// - Accent-insensitive / case-insensitive cho tiếng Việt.
/// - Pagination bắt buộc.
/// - Projection sau khi Count.
/// - Ranking riêng cho relevance.
/// </summary>
public sealed class BookSearchService : IBookSearchService
{
    private const int DefaultPage = 1;
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 50;

    /// <summary>
    /// Vietnamese collation:
    /// CI = Case Insensitive
    /// AI = Accent Insensitive
    /// 
    /// Nhờ đó:
    /// "Việt Nam"
    /// "viet nam"
    /// "VIỆT NAM"
    /// có thể được tìm tương đương trên SQL Server.
    /// </summary>
    private const string SearchCollation =
        "Vietnamese_100_CI_AI";

    private readonly AppDbContext _context;
    private readonly ILogger<BookSearchService> _logger;

    public BookSearchService(
        AppDbContext context,
        ILogger<BookSearchService> logger)
    {
        _context = context;
        _logger = logger;
    }


    // =====================================================
    // SEARCH
    // =====================================================

    public async Task<BookSearchResponse> SearchAsync(
        BookSearchRequest request,
        CancellationToken cancellationToken = default)
    {
        request ??= new BookSearchRequest();

        NormalizeRequest(request);

        CheckCancellation(cancellationToken);

        IQueryable<Book> query = BuildBaseQuery(
            request.IncludeDeleted);

        // -------------------------------------------------
        // ADVANCED FILTER
        // -------------------------------------------------

        query = ApplyAdvancedFilter(
            query,
            request);

        // -------------------------------------------------
        // KEYWORD SEARCH
        // -------------------------------------------------

        query = ApplySearchMode(
            query,
            request);

        CheckCancellation(cancellationToken);

        // -------------------------------------------------
        // TOTAL COUNT
        // -------------------------------------------------

        var totalCount = await query.CountAsync(
            cancellationToken);

        // -------------------------------------------------
        // FACETS
        // -------------------------------------------------
        //
        // Facet phải được tính trên tập kết quả sau filter/search.
        // Không Include navigation.
        // -------------------------------------------------

        var facets = await BuildFacetsAsync(
            query,
            cancellationToken);

        // -------------------------------------------------
        // SORT
        // -------------------------------------------------

        query = ApplySorting(
            query,
            request);

        // -------------------------------------------------
        // PROJECTION
        // -------------------------------------------------

        query = ApplyProjection(query);

        // -------------------------------------------------
        // PAGINATION
        // -------------------------------------------------

        var skip = checked(
            (request.Page - 1) * request.PageSize);

        var books = await query
            .Skip(skip)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        CheckCancellation(cancellationToken);

        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(
                totalCount /
                (double)request.PageSize);

        _logger.LogInformation(
            "BOOK SEARCH | Keyword={Keyword} | Mode={Mode} | Page={Page} | PageSize={PageSize} | Total={Total} | Returned={Returned}",
            request.Keyword,
            request.Mode,
            request.Page,
            request.PageSize,
            totalCount,
            books.Count);

        return new BookSearchResponse
        {
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
            TotalPages = totalPages,
            Facets = facets,
            Items = books
                .Select(x => MapBook(x))
                .ToList()
        };
    }


    // =====================================================
    // NORMALIZE REQUEST
    // =====================================================

    private static void NormalizeRequest(
        BookSearchRequest request)
    {
        request.Keyword =
            NormalizeKeyword(request.Keyword);

        request.Mode =
            NormalizeMode(request.Mode);

        request.Sort =
            NormalizeSort(request.Sort);

        request.PageSize =
            Math.Clamp(
                request.PageSize,
                1,
                MaxPageSize);

        // Giới hạn Page để phép tính Skip không bị tràn số nguyên.
        var maxPage = int.MaxValue / request.PageSize;
        request.Page =
            Math.Clamp(
                request.Page,
                DefaultPage,
                maxPage);

        request.Type =
            NormalizeNullable(request.Type);

        if (string.Equals(
                request.Type,
                "all",
                StringComparison.OrdinalIgnoreCase))
        {
            request.Type = null;
        }

        request.DocumentType =
            NormalizeNullable(request.DocumentType);

        if (string.Equals(
                request.DocumentType,
                "all",
                StringComparison.OrdinalIgnoreCase))
        {
            request.DocumentType = null;
        }

        request.Language =
            NormalizeNullable(request.Language);

        if (string.Equals(
                request.Language,
                "all",
                StringComparison.OrdinalIgnoreCase))
        {
            request.Language = null;
        }

        request.Title =
            NormalizeNullable(request.Title);

        request.Author =
            NormalizeNullable(request.Author);

        request.AuthorId =
            NormalizeNullable(request.AuthorId);

        request.Publisher =
            NormalizeNullable(request.Publisher);

        request.PublisherId =
            NormalizeNullable(request.PublisherId);

        request.CategoryId =
            NormalizeNullable(request.CategoryId);

        request.Subject =
            NormalizeNullable(request.Subject);

        request.SubjectId =
            NormalizeNullable(request.SubjectId);

        request.Isbn =
            NormalizeNullable(request.Isbn);

        request.AccessionNumber =
            NormalizeNullable(request.AccessionNumber);

        request.DeweyCode =
            NormalizeNullable(request.DeweyCode);

        request.CallNumber =
            NormalizeNullable(request.CallNumber);

        request.MarcTag =
            NormalizeNullable(request.MarcTag);

        request.MarcCode =
            NormalizeNullable(request.MarcCode);

        request.MarcValue =
            NormalizeNullable(request.MarcValue);

        if (request.FromYear.HasValue &&
            request.ToYear.HasValue &&
            request.FromYear > request.ToYear)
        {
            (
                request.FromYear,
                request.ToYear
            ) = (
                request.ToYear,
                request.FromYear
            );
        }
    }


    private static string NormalizeKeyword(
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        value = value
            .Replace("\t", " ")
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Trim();

        while (value.Contains("  ",
                   StringComparison.Ordinal))
        {
            value = value.Replace(
                "  ",
                " ",
                StringComparison.Ordinal);
        }

        return value;
    }


    private static string? NormalizeNullable(
        string? value)
    {
        var normalized =
            NormalizeKeyword(value);

        return string.IsNullOrWhiteSpace(normalized)
            ? null
            : normalized;
    }


    private static string NormalizeMode(
        string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode))
            return "all";

        return mode
            .Trim()
            .ToLowerInvariant();
    }


    private static string NormalizeSort(
        string? sort)
    {
        if (string.IsNullOrWhiteSpace(sort))
            return "relevance";

        return sort
            .Trim()
            .ToLowerInvariant();
    }


    // =====================================================
    // TOKENIZE
    // =====================================================

    private static List<string> TokenizeKeyword(
        string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return new List<string>();

        return keyword
            .Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct(
                StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(x => x.Length)
            .ToList();
    }


    // =====================================================
    // BASE QUERY
    // =====================================================

    private IQueryable<Book> BuildBaseQuery(
        bool includeDeleted)
    {
        var query = _context.Books
            .AsNoTracking();

        if (!includeDeleted)
        {
            query = query.Where(
                x => !x.IsDeleted);
        }

        return query;
    }

    // =====================================================
    // ADVANCED FILTER
    // =====================================================


    private IQueryable<Book> ApplyAdvancedFilter(
        IQueryable<Book> query,
        BookSearchRequest request)
    {
        // =====================================================
        // TITLE
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            var title = request.Title.Trim();

            query = query.Where(x =>
                x.Title != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        x.Title,
                        SearchCollation),
                    $"%{title}%"));
        }

        // =====================================================
        // AUTHOR
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.AuthorId))
        {
            var authorId = request.AuthorId;

            query = query.Where(x =>
                x.BookAuthors.Any(ba =>
                    ba.AuthorId == authorId));
        }
        else if (!string.IsNullOrWhiteSpace(request.Author))
        {
            var author = request.Author.Trim();

            query = query.Where(x =>
                x.BookAuthors.Any(ba =>
                    ba.Author != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            ba.Author.Name,
                            SearchCollation),
                        $"%{author}%")));
        }

        // =====================================================
        // PUBLISHER
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.PublisherId))
        {
            var publisherId = request.PublisherId;

            query = query.Where(x =>
                x.BookPublishers.Any(bp =>
                    bp.PublisherId == publisherId));
        }
        else if (!string.IsNullOrWhiteSpace(request.Publisher))
        {
            var publisher = request.Publisher.Trim();

            query = query.Where(x =>
                x.BookPublishers.Any(bp =>
                    bp.Publisher != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            bp.Publisher.Name,
                            SearchCollation),
                        $"%{publisher}%")));
        }

        // =====================================================
        // CATEGORY
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.CategoryId))
        {
            var categoryId = request.CategoryId;

            query = query.Where(x =>
                x.BookCategories.Any(bc =>
                    bc.CategoryId == categoryId));
        }

        // =====================================================
        // SUBJECT
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.SubjectId))
        {
            var subjectId = request.SubjectId;

            query = query.Where(x =>
                x.BookSubjects.Any(bs =>
                    bs.SubjectId == subjectId));
        }
        else if (!string.IsNullOrWhiteSpace(request.Subject))
        {
            var subject = request.Subject.Trim();

            query = query.Where(x =>
                x.BookSubjects.Any(bs =>
                    bs.Subject != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            bs.Subject.Name,
                            SearchCollation),
                        $"%{subject}%")));
        }

        // =====================================================
        // ISBN
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.Isbn))
        {
            var isbn = request.Isbn.Trim();

            query = query.Where(x =>
                x.Isbn != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        x.Isbn,
                        SearchCollation),
                    $"%{isbn}%"));
        }

        // =====================================================
        // ACCESSION NUMBER
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.AccessionNumber))
        {
            var accession = request.AccessionNumber.Trim();

            query = query.Where(x =>
                x.AccessionNumber != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        x.AccessionNumber,
                        SearchCollation),
                    $"%{accession}%"));
        }

        // =====================================================
        // DEWEY / DDC
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.DeweyCode))
        {
            var ddc = request.DeweyCode.Trim();

            query = query.Where(x =>
                x.DeweyCode != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        x.DeweyCode,
                        SearchCollation),
                    $"%{ddc}%"));
        }

        // =====================================================
        // CALL NUMBER
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.CallNumber))
        {
            var callNumber = request.CallNumber.Trim();

            query = query.Where(x =>
                x.CallNumber != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        x.CallNumber,
                        SearchCollation),
                    $"%{callNumber}%"));
        }

        // =====================================================
        // PUBLISH YEAR
        // =====================================================

        if (request.FromYear.HasValue)
        {
            var fromYear = request.FromYear.Value;

            query = query.Where(x =>
                x.PublishYear >= fromYear);
        }

        if (request.ToYear.HasValue)
        {
            var toYear = request.ToYear.Value;

            query = query.Where(x =>
                x.PublishYear <= toYear);
        }

        // =====================================================
        // AVAILABILITY
        // =====================================================

        if (request.OnlyAvailable && request.OnlyUnavailable)
        {
            throw new ArgumentException(
                "Không thể đồng thời lọc tài liệu còn trong kho và đã hết trong kho.");
        }

        if (request.OnlyAvailable)
        {
            query = query.Where(x =>
                x.Quantity > 0);
        }
        else if (request.OnlyUnavailable)
        {
            query = query.Where(x =>
                x.Quantity <= 0);
        }

        // =====================================================
        // ONLINE ONLY
        // =====================================================

        if (request.OnlyOnline)
        {
            query = query.Where(x =>
                x.Type == "ebook" ||
                x.Type == "audiobook");
        }

        // =====================================================
        // DOCUMENT TYPE
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.DocumentType))
        {
            var documentType = request.DocumentType;

            query = query.Where(x =>
                x.DocumentType != null &&
                EF.Functions.Collate(
                    x.DocumentType,
                    SearchCollation)
                ==
                EF.Functions.Collate(
                    documentType,
                    SearchCollation));
        }

        // =====================================================
        // BOOK TYPE
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.Type))
        {
            var type = request.Type;

            query = query.Where(x =>
                x.Type == type);
        }

        // =====================================================
        // LANGUAGE
        // =====================================================

        if (!string.IsNullOrWhiteSpace(request.Language))
        {
            var language = request.Language;

            query = query.Where(x =>
                x.Language != null &&
                EF.Functions.Collate(
                    x.Language,
                    SearchCollation)
                ==
                EF.Functions.Collate(
                    language,
                    SearchCollation));
        }

        // =====================================================
        // MARC21
        //
        // Tag, Code và Value phải thuộc cùng một MarcRecord.
        //
        // Book
        //   -> MarcRecords
        //       -> Subfields
        // =====================================================

        var marcTag = request.MarcTag;
        var marcCode = request.MarcCode;
        var marcValue = request.MarcValue;

        if (marcTag != null ||
            marcCode != null ||
            marcValue != null)
        {
            query = query.Where(book =>
                book.MarcRecords.Any(record =>

                    // Tag phải khớp nếu người dùng nhập
                    (
                        marcTag == null ||
                        record.Tag == marcTag
                    )

                    &&

                    // Nếu không nhập Code và Value,
                    // chỉ cần tồn tại MarcRecord phù hợp.
                    (
                        (
                            marcCode == null &&
                            marcValue == null
                        )

                        ||

                        // Code và Value phải thuộc
                        // cùng một MarcRecord.
                        record.Subfields.Any(subfield =>

                            // Subfield Code
                            (
                                marcCode == null ||
                                subfield.Code == marcCode
                            )

                            &&

                            // Subfield Value
                            (
                                marcValue == null ||
                                EF.Functions.Like(
                                    EF.Functions.Collate(
                                        subfield.Value,
                                        SearchCollation),
                                    $"%{marcValue}%")
                            )
                        )
                    )
                )
            );
        }

        return query;
    }



    // =====================================================
    // SEARCH MODE
    // =====================================================

    private IQueryable<Book> ApplySearchMode(
        IQueryable<Book> query,
        BookSearchRequest request)
    {
        if (string.IsNullOrWhiteSpace(
                request.Keyword))
        {
            return query;
        }

        var keyword =
            request.Keyword.Trim();

        return request.Mode switch
        {
            "title" =>
                SearchTitle(
                    query,
                    keyword),

            "author" =>
                SearchAuthor(
                    query,
                    keyword),

            "subject" =>
                SearchSubject(
                    query,
                    keyword),

            "isbn" =>
                SearchIsbn(
                    query,
                    keyword),

            "accession" =>
                SearchAccession(
                    query,
                    keyword),

            "ddc" =>
                SearchDdc(
                    query,
                    keyword),

            "callnumber" =>
                SearchCallNumber(
                    query,
                    keyword),

            "marc" =>
                SearchMarc(
                    query,
                    keyword),

            _ =>
                SearchEverywhere(
                    query,
                    keyword)
        };
    }


    // =====================================================
    // TITLE
    // =====================================================

    private IQueryable<Book> SearchTitle(
        IQueryable<Book> query,
        string keyword)
    {
        var tokens =
            TokenizeKeyword(
                NormalizeKeyword(keyword));

        if (tokens.Count == 0)
            return query;

        foreach (var token in tokens)
        {
            var currentToken = token;

            query = query.Where(x =>
                x.Title != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        x.Title,
                        SearchCollation),
                    $"%{currentToken}%"));
        }

        return query;
    }


    // =====================================================
    // AUTHOR
    // =====================================================

    private IQueryable<Book> SearchAuthor(
        IQueryable<Book> query,
        string keyword)
    {
        var tokens =
            TokenizeKeyword(
                NormalizeKeyword(keyword));

        if (tokens.Count == 0)
            return query;

        foreach (var token in tokens)
        {
            var currentToken = token;

            query = query.Where(x =>
                x.BookAuthors.Any(ba =>
                    ba.Author != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            ba.Author.Name,
                            SearchCollation),
                        $"%{currentToken}%")));
        }

        return query;
    }


    // =====================================================
    // SUBJECT
    // =====================================================

    private IQueryable<Book> SearchSubject(
        IQueryable<Book> query,
        string keyword)
    {
        var tokens =
            TokenizeKeyword(
                NormalizeKeyword(keyword));

        if (tokens.Count == 0)
            return query;

        foreach (var token in tokens)
        {
            var currentToken = token;

            query = query.Where(x =>
                x.BookSubjects.Any(bs =>
                    bs.Subject != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            bs.Subject.Name,
                            SearchCollation),
                        $"%{currentToken}%")));
        }

        return query;
    }


    // =====================================================
    // ISBN
    // =====================================================

    private IQueryable<Book> SearchIsbn(
        IQueryable<Book> query,
        string keyword)
    {
        return query.Where(x =>
            x.Isbn != null &&
            EF.Functions.Like(
                x.Isbn,
                $"%{keyword}%"));
    }


    // =====================================================
    // ACCESSION
    // =====================================================

    private IQueryable<Book> SearchAccession(
        IQueryable<Book> query,
        string keyword)
    {
        return query.Where(x =>
            x.AccessionNumber != null &&
            EF.Functions.Like(
                x.AccessionNumber,
                $"%{keyword}%"));
    }


    // =====================================================
    // DDC
    // =====================================================

    private IQueryable<Book> SearchDdc(
        IQueryable<Book> query,
        string keyword)
    {
        return query.Where(x =>
            x.DeweyCode != null &&
            EF.Functions.Like(
                x.DeweyCode,
                $"%{keyword}%"));
    }


    // =====================================================
    // CALL NUMBER
    // =====================================================

    private IQueryable<Book> SearchCallNumber(
        IQueryable<Book> query,
        string keyword)
    {
        return query.Where(x =>
            x.CallNumber != null &&
            EF.Functions.Like(
                x.CallNumber,
                $"%{keyword}%"));
    }

    // =====================================================
    // MARC
    // =====================================================

    private IQueryable<Book> SearchMarc(
        IQueryable<Book> query,
        string keyword)
    {
        var tokens =
            TokenizeKeyword(
                NormalizeKeyword(keyword));

        if (tokens.Count == 0)
            return query;

        foreach (var token in tokens)
        {
            var currentToken = token;

            query = query.Where(book =>
                _context.MarcSubfields.Any(subfield =>
                    subfield.MarcRecord != null &&
                    subfield.MarcRecord.BookId == book.Id &&
                    subfield.Value != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            subfield.Value,
                            SearchCollation),
                        $"%{currentToken}%")));
        }

        return query;
    }


    // =====================================================
    // SEARCH ALL
    // =====================================================

    private IQueryable<Book> SearchEverywhere(
      IQueryable<Book> query,
      string keyword)
    {
        var tokens =
            TokenizeKeyword(
                NormalizeKeyword(keyword));

        if (tokens.Count == 0)
            return query;

        foreach (var token in tokens)
        {
            var currentToken = token;

            query = query.Where(book =>

                // =================================================
                // TITLE
                // =================================================
                (
                    book.Title != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            book.Title,
                            SearchCollation),
                        $"%{currentToken}%")
                )

                ||

                // =================================================
                // AUTHORS
                // =================================================
                book.BookAuthors.Any(ba =>
                    ba.Author != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            ba.Author.Name,
                            SearchCollation),
                        $"%{currentToken}%"))

                ||

                // =================================================
                // PUBLISHERS
                // =================================================
                book.BookPublishers.Any(bp =>
                    bp.Publisher != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            bp.Publisher.Name,
                            SearchCollation),
                        $"%{currentToken}%"))

                ||

                // =================================================
                // CATEGORIES
                // =================================================
                book.BookCategories.Any(bc =>
                    bc.Category != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            bc.Category.Name,
                            SearchCollation),
                        $"%{currentToken}%"))

                ||

                // =================================================
                // SUBJECT
                // =================================================
                book.BookSubjects.Any(bs =>
                    bs.Subject != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            bs.Subject.Name,
                            SearchCollation),
                        $"%{currentToken}%"))

                ||

                // =================================================
                // ISBN
                // =================================================
                (
                    book.Isbn != null &&
                    EF.Functions.Like(
                        book.Isbn,
                        $"%{currentToken}%")
                )

                ||

                // =================================================
                // ACCESSION NUMBER
                // =================================================
                (
                    book.AccessionNumber != null &&
                    EF.Functions.Like(
                        book.AccessionNumber,
                        $"%{currentToken}%")
                )

                ||

                // =================================================
                // DEWEY / DDC
                // =================================================
                (
                    book.DeweyCode != null &&
                    EF.Functions.Like(
                        book.DeweyCode,
                        $"%{currentToken}%")
                )

                ||

                // =================================================
                // CALL NUMBER
                // =================================================
                (
                    book.CallNumber != null &&
                    EF.Functions.Like(
                        book.CallNumber,
                        $"%{currentToken}%")
                )

                ||

                // =================================================
                // MARC
                // =================================================
                _context.MarcSubfields.Any(subfield =>
                    subfield.MarcRecord != null &&
                    subfield.MarcRecord.BookId == book.Id &&
                    subfield.Value != null &&
                    EF.Functions.Like(
                        EF.Functions.Collate(
                            subfield.Value,
                            SearchCollation),
                        $"%{currentToken}%"))
            );
        }

        return query;
    }


    // =====================================================
    // SORTING
    // =====================================================

    private IQueryable<Book> ApplySorting(
        IQueryable<Book> query,
        BookSearchRequest request)
    {
        return request.Sort switch
        {
            "title" =>
                query
                    .OrderBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "title_desc" =>
                query
                    .OrderByDescending(x => x.Title)
                    .ThenBy(x => x.Id),

            "year" =>
                query
                    .OrderByDescending(
                        x => x.PublishYear ?? 0)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "year_asc" =>
                query
                    .OrderBy(
                        x => x.PublishYear ??
                             int.MaxValue)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "views" =>
                query
                    .OrderByDescending(x => x.Views)
                    .ThenByDescending(
                        x => x.AverageRating)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "rating" =>
                query
                    .OrderByDescending(
                        x => x.AverageRating)
                    .ThenByDescending(
                        x => x.RatingCount)
                    .ThenByDescending(
                        x => x.Views)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "favorite" =>
                query
                    .OrderByDescending(
                        x => x.FavoriteCount)
                    .ThenByDescending(
                        x => x.Views)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "available" =>
                query
                    .OrderByDescending(
                        x => x.Quantity > 0)
                    .ThenByDescending(
                        x => x.Quantity)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "newest" =>
                query
                    .OrderByDescending(
                        x => x.UpdatedAt ??
                             x.CreatedAt)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            "oldest" =>
                query
                    .OrderBy(
                        x => x.CreatedAt)
                    .ThenBy(x => x.Title)
                    .ThenBy(x => x.Id),

            _ =>
                ApplyRelevanceRanking(
                    query,
                    request.Keyword)
        };
    }


    // =====================================================
    // RELEVANCE RANKING
    // =====================================================

    // =====================================================
    // RELEVANCE RANKING
    // =====================================================

    private IQueryable<Book> ApplyRelevanceRanking(
      IQueryable<Book> query,
      string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return query
                .OrderByDescending(x => x.Views)
                .ThenByDescending(x => x.AverageRating)
                .ThenByDescending(x => x.Quantity)
                .ThenBy(x => x.Title)
                .ThenBy(x => x.Id);
        }

        keyword = NormalizeKeyword(keyword);

        // -------------------------------------------------
        // TITLE EXACT
        // -------------------------------------------------

        IOrderedQueryable<Book> orderedQuery =
            query.OrderByDescending(x =>
                x.Title != null &&
                EF.Functions.Collate(
                    x.Title,
                    SearchCollation)
                ==
                EF.Functions.Collate(
                    keyword,
                    SearchCollation));

        // -------------------------------------------------
        // TITLE STARTS WITH
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.Title != null &&
            EF.Functions.Like(
                EF.Functions.Collate(
                    x.Title,
                    SearchCollation),
                $"{keyword}%"));

        // -------------------------------------------------
        // TITLE CONTAINS FULL PHRASE
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.Title != null &&
            EF.Functions.Like(
                EF.Functions.Collate(
                    x.Title,
                    SearchCollation),
                $"%{keyword}%"));

        // -------------------------------------------------
        // AUTHOR EXACT
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.BookAuthors.Any(ba =>
                ba.Author != null &&
                EF.Functions.Collate(
                    ba.Author.Name,
                    SearchCollation)
                ==
                EF.Functions.Collate(
                    keyword,
                    SearchCollation)));

        // -------------------------------------------------
        // AUTHOR CONTAINS
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.BookAuthors.Any(ba =>
                ba.Author != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        ba.Author.Name,
                        SearchCollation),
                    $"%{keyword}%")));

        // -------------------------------------------------
        // PUBLISHER
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.BookPublishers.Any(bp =>
                bp.Publisher != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        bp.Publisher.Name,
                        SearchCollation),
                    $"%{keyword}%")));

        // -------------------------------------------------
        // CATEGORY
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.BookCategories.Any(bc =>
                bc.Category != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        bc.Category.Name,
                        SearchCollation),
                    $"%{keyword}%")));

        // -------------------------------------------------
        // SUBJECT
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.BookSubjects.Any(bs =>
                bs.Subject != null &&
                EF.Functions.Like(
                    EF.Functions.Collate(
                        bs.Subject.Name,
                        SearchCollation),
                    $"%{keyword}%")));

        // -------------------------------------------------
        // ISBN EXACT
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.Isbn != null &&
            x.Isbn == keyword);

        // -------------------------------------------------
        // ACCESSION EXACT
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.AccessionNumber != null &&
            x.AccessionNumber == keyword);

        // -------------------------------------------------
        // DDC EXACT
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.DeweyCode != null &&
            x.DeweyCode == keyword);

        // -------------------------------------------------
        // CALL NUMBER EXACT
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(x =>
            x.CallNumber != null &&
            x.CallNumber == keyword);

        // -------------------------------------------------
        // AVAILABLE
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.Quantity > 0);

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.Quantity);

        // -------------------------------------------------
        // CONTENT QUALITY
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(
            x => !string.IsNullOrWhiteSpace(x.Image));

        orderedQuery = orderedQuery.ThenByDescending(
            x => !string.IsNullOrWhiteSpace(x.Summary));

        // -------------------------------------------------
        // POPULARITY
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.AverageRating);

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.RatingCount);

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.FavoriteCount);

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.Views);

        // -------------------------------------------------
        // UPDATED
        // -------------------------------------------------

        orderedQuery = orderedQuery.ThenByDescending(
            x => x.UpdatedAt ?? x.CreatedAt);

        // -------------------------------------------------
        // STABLE SORT
        // -------------------------------------------------

        orderedQuery = orderedQuery
            .ThenBy(x => x.Title)
            .ThenBy(x => x.Id);

        return orderedQuery;
    }


    // =====================================================
    // PROJECTION
    // =====================================================

    private IQueryable<Book> ApplyProjection(
       IQueryable<Book> query)
    {
        return query.Select(x =>
            new Book
            {
                Id = x.Id,

                Slug = x.Slug,

                Title = x.Title,

                Type = x.Type,

                DocumentType =
                    x.DocumentType,

                Description =
                    string.IsNullOrWhiteSpace(
                        x.Description)
                        ? null
                        : x.Description.Length > 3000
                            ? x.Description.Substring(
                                0,
                                3000)
                            : x.Description,

                Summary =
                    string.IsNullOrWhiteSpace(
                        x.Summary)
                        ? null
                        : x.Summary.Length > 3000
                            ? x.Summary.Substring(
                                0,
                                3000)
                            : x.Summary,

                Image =
                    string.IsNullOrWhiteSpace(
                        x.Image)
                        ? null
                        : x.Image.Replace(
                            "\\",
                            "/"),

                PublishYear =
                    x.PublishYear,

                Isbn =
                    x.Isbn,

                DeweyCode =
                    x.DeweyCode,

                CallNumber =
                    x.CallNumber,

                AccessionNumber =
                    x.AccessionNumber,

                Views =
                    x.Views,

                Quantity =
                    x.Quantity,

                FavoriteCount =
                    x.FavoriteCount,

                AverageRating =
                    x.AverageRating,

                RatingCount =
                    x.RatingCount,

                // =================================================
                // LEGACY AUTHOR
                //
                // Giữ lại để tương thích code cũ.
                // =================================================

                Author =
                    x.Author == null
                        ? null
                        : new Author
                        {
                            Id = x.Author.Id,

                            Name =
                                x.Author.Name ??
                                string.Empty
                        },

                // =================================================
                // LEGACY PUBLISHER
                // =================================================

                Publisher =
                    x.Publisher == null
                        ? null
                        : new Publisher
                        {
                            Id = x.Publisher.Id,

                            Name =
                                x.Publisher.Name ??
                                string.Empty
                        },

                // =================================================
                // LEGACY CATEGORY
                // =================================================

                Category =
                    x.Category == null
                        ? null
                        : new Category
                        {
                            Id = x.Category.Id,

                            Name =
                                x.Category.Name ??
                                string.Empty
                        },

                // =================================================
                // MULTIPLE AUTHORS
                // =================================================

                BookAuthors =
                    x.BookAuthors
                        .Where(ba =>
                            ba.Author != null &&
                            !string.IsNullOrWhiteSpace(
                                ba.Author.Name))
                        .OrderBy(ba =>
                            ba.Author!.Name)
                        .Select(ba =>
                            new BookAuthor
                            {
                                BookId = x.Id,

                                AuthorId =
                                    ba.AuthorId,

                                Author =
                                    new Author
                                    {
                                        Id =
                                            ba.Author!.Id,

                                        Name =
                                            ba.Author.Name ??
                                            string.Empty
                                    }
                            })
                        .ToList(),

                // =================================================
                // MULTIPLE CATEGORIES
                // =================================================

                BookCategories =
                    x.BookCategories
                        .Where(bc =>
                            bc.Category != null &&
                            !string.IsNullOrWhiteSpace(
                                bc.Category.Name))
                        .OrderBy(bc =>
                            bc.Category!.Name)
                        .Select(bc =>
                            new BookCategory
                            {
                                BookId = x.Id,

                                CategoryId =
                                    bc.CategoryId,

                                Category =
                                    new Category
                                    {
                                        Id =
                                            bc.Category!.Id,

                                        Name =
                                            bc.Category.Name ??
                                            string.Empty
                                    }
                            })
                        .ToList(),

                // =================================================
                // MULTIPLE PUBLISHERS
                // =================================================

                BookPublishers =
                    x.BookPublishers
                        .Where(bp =>
                            bp.Publisher != null &&
                            !string.IsNullOrWhiteSpace(
                                bp.Publisher.Name))
                        .OrderBy(bp =>
                            bp.Publisher!.Name)
                        .Select(bp =>
                            new BookPublisher
                            {
                                BookId = x.Id,

                                PublisherId =
                                    bp.PublisherId,

                                Publisher =
                                    new Publisher
                                    {
                                        Id =
                                            bp.Publisher!.Id,

                                        Name =
                                            bp.Publisher.Name ??
                                            string.Empty
                                    }
                            })
                        .ToList(),

                // =================================================
                // SUBJECTS
                // =================================================

                BookSubjects =
                    x.BookSubjects
                        .Where(bs =>
                            bs.Subject != null &&
                            !bs.Subject.IsDeleted &&
                            !string.IsNullOrWhiteSpace(
                                bs.Subject.Name))
                        .OrderBy(bs =>
                            bs.Subject!.Name)
                        .Take(5)
                        .Select(bs =>
                            new BookSubject
                            {
                                SubjectId =
                                    bs.SubjectId,

                                Subject =
                                    new Subject
                                    {
                                        Id =
                                            bs.Subject!.Id,

                                        Name =
                                            bs.Subject.Name ??
                                            string.Empty
                                    }
                            })
                        .ToList()
            });
    }


    // =====================================================
    // MAP RESULT
    // =====================================================

    private static BookSearchResult MapBook(
     Book book)
    {
        // -------------------------------------------------
        // IMAGE
        // -------------------------------------------------

        var image =
            NormalizeImagePath(
                book.Image);


        // -------------------------------------------------
        // AUTHORS
        // -------------------------------------------------

        var author = "Đang cập nhật";

        if (book.BookAuthors != null &&
            book.BookAuthors.Count > 0)
        {
            var authors =
                book.BookAuthors
                    .Where(x =>
                        x.Author != null &&
                        !string.IsNullOrWhiteSpace(
                            x.Author.Name))
                    .Select(x =>
                        x.Author!.Name)
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x))
                    .Distinct(
                        StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x)
                    .ToList();

            if (authors.Count > 0)
            {
                author =
                    string.Join(
                        ", ",
                        authors);
            }
        }

        // Fallback dữ liệu cũ
        if (author == "Đang cập nhật" &&
            !string.IsNullOrWhiteSpace(
                book.Author?.Name))
        {
            author = book.Author.Name;
        }


        // -------------------------------------------------
        // PUBLISHERS
        // -------------------------------------------------

        var publisher = string.Empty;

        if (book.BookPublishers != null &&
            book.BookPublishers.Count > 0)
        {
            publisher =
                string.Join(
                    ", ",
                    book.BookPublishers
                        .Where(x =>
                            x.Publisher != null &&
                            !string.IsNullOrWhiteSpace(
                                x.Publisher.Name))
                        .Select(x =>
                            x.Publisher!.Name)
                        .Where(x =>
                            !string.IsNullOrWhiteSpace(x))
                        .Distinct(
                            StringComparer.OrdinalIgnoreCase)
                        .OrderBy(x => x));
        }

        // Fallback dữ liệu cũ
        if (string.IsNullOrWhiteSpace(publisher) &&
            !string.IsNullOrWhiteSpace(
                book.Publisher?.Name))
        {
            publisher = book.Publisher.Name;
        }


        // -------------------------------------------------
        // CATEGORIES
        // -------------------------------------------------

        var category = string.Empty;

        if (book.BookCategories != null &&
            book.BookCategories.Count > 0)
        {
            category =
                string.Join(
                    ", ",
                    book.BookCategories
                        .Where(x =>
                            x.Category != null &&
                            !string.IsNullOrWhiteSpace(
                                x.Category.Name))
                        .Select(x =>
                            x.Category!.Name)
                        .Where(x =>
                            !string.IsNullOrWhiteSpace(x))
                        .Distinct(
                            StringComparer.OrdinalIgnoreCase)
                        .OrderBy(x => x));
        }

        // Fallback dữ liệu cũ
        if (string.IsNullOrWhiteSpace(category) &&
            !string.IsNullOrWhiteSpace(
                book.Category?.Name))
        {
            category = book.Category.Name;
        }


        // -------------------------------------------------
        // SUBJECT
        // -------------------------------------------------

        var subject = string.Empty;

        if (book.BookSubjects != null)
        {
            subject =
                string.Join(
                    ", ",
                    book.BookSubjects
                        .Where(x =>
                            x.Subject != null)
                        .Select(x =>
                            x.Subject!.Name)
                        .Where(x =>
                            !string.IsNullOrWhiteSpace(x))
                        .Distinct(
                            StringComparer.OrdinalIgnoreCase)
                        .OrderBy(x => x)
                        .Take(5));
        }


        // -------------------------------------------------
        // SUMMARY
        // -------------------------------------------------

        var summary =
            !string.IsNullOrWhiteSpace(
                book.Summary)
                ? book.Summary
                : book.Description;


        // -------------------------------------------------
        // DESCRIPTION
        // -------------------------------------------------

        var description =
            book.Description ??
            string.Empty;

        if (description.Length > 500)
        {
            description =
                description[..500] + "...";
        }


        // -------------------------------------------------
        // RESULT
        // -------------------------------------------------

        return new BookSearchResult
        {
            Id =
                book.Id,

            Slug =
                book.Slug ??
                string.Empty,

            Title =
                book.Title ??
                string.Empty,

            Type =
                string.IsNullOrWhiteSpace(
                    book.Type)
                    ? "ebook"
                    : book.Type,

            DocumentType =
                book.DocumentType,

            Author =
                author,

            Publisher =
                publisher,

            Category =
                category,

            Subject =
                subject,

            Summary =
                summary,

            Description =
                description,

            Image =
                image,

            Isbn =
                book.Isbn,

            DeweyCode =
                book.DeweyCode,

            CallNumber =
                book.CallNumber,

            AccessionNumber =
                book.AccessionNumber,

            PublishYear =
                book.PublishYear > 0
                    ? book.PublishYear
                    : null,

            Views =
                book.Views,

            FavoriteCount =
                book.FavoriteCount,

            AverageRating =
                Math.Round(
                    book.AverageRating,
                    1),

            RatingCount =
                book.RatingCount,

            Quantity =
                book.Quantity
        };
    }


    private static string NormalizeImagePath(
        string? image)
    {
        if (string.IsNullOrWhiteSpace(image))
            return "/images/no-book.png";

        image = image.Trim();

        if (image.StartsWith(
                "http://",
                StringComparison.OrdinalIgnoreCase) ||
            image.StartsWith(
                "https://",
                StringComparison.OrdinalIgnoreCase))
        {
            return image;
        }

        image =
            image.Replace("\\", "/");

        while (image.Contains("//",
                   StringComparison.Ordinal))
        {
            image = image.Replace(
                "//",
                "/",
                StringComparison.Ordinal);
        }

        if (!image.StartsWith("/"))
        {
            image = "/" + image;
        }

        return image;
    }


    // =====================================================
    // FACETS
    // =====================================================

    private async Task<SearchFacetResponse>
        BuildFacetsAsync(
            IQueryable<Book> query,
            CancellationToken cancellationToken)
    {
        // Chạy tuần tự để tránh DbContext
        // bị concurrent query.
        return new SearchFacetResponse
        {
            Categories =
                await BuildCategoryFacetsAsync(
                    query,
                    cancellationToken),

            Subjects =
                await BuildSubjectFacetsAsync(
                    query,
                    cancellationToken),

            Authors =
                await BuildAuthorFacetsAsync(
                    query,
                    cancellationToken),

            Publishers =
                await BuildPublisherFacetsAsync(
                    query,
                    cancellationToken),

            Languages =
                await BuildLanguageFacetsAsync(
                    query,
                    cancellationToken),

            DocumentTypes =
                await BuildDocumentTypeFacetsAsync(
                    query,
                    cancellationToken)
        };
    }


    private async Task<List<SearchFacetItem>>
      BuildCategoryFacetsAsync(
          IQueryable<Book> query,
          CancellationToken cancellationToken)
    {
        return await query
            .SelectMany(x => x.BookCategories)
            .Where(x =>
                x.Category != null &&
                !string.IsNullOrWhiteSpace(
                    x.Category.Name))
            .GroupBy(x => new
            {
                x.Category!.Id,
                x.Category.Name
            })
            .Select(g =>
                new SearchFacetItem
                {
                    Id =
                        g.Key.Id,

                    Name =
                        g.Key.Name,

                    Count =
                        g.Select(x => x.BookId)
                            .Distinct()
                            .Count()
                })
            .OrderByDescending(
                x => x.Count)
            .ThenBy(
                x => x.Name)
            .ToListAsync(
                cancellationToken);
    }


    private async Task<List<SearchFacetItem>>
        BuildSubjectFacetsAsync(
            IQueryable<Book> query,
            CancellationToken cancellationToken)
    {
        return await query
            .SelectMany(
                x => x.BookSubjects)
            .Where(x =>
                x.Subject != null &&
                !x.Subject.IsDeleted &&
                !string.IsNullOrWhiteSpace(
                    x.Subject.Name))
            .GroupBy(x => new
            {
                x.Subject!.Id,
                x.Subject.Name
            })
            .Select(g =>
                new SearchFacetItem
                {
                    Id = g.Key.Id,

                    Name =
                        g.Key.Name,

                    Count =
                        g.Count()
                })
            .OrderByDescending(
                x => x.Count)
            .ThenBy(
                x => x.Name)
            .ToListAsync(
                cancellationToken);
    }


    private async Task<List<SearchFacetItem>>
     BuildAuthorFacetsAsync(
         IQueryable<Book> query,
         CancellationToken cancellationToken)
    {
        return await query
            .SelectMany(x => x.BookAuthors)
            .Where(x =>
                x.Author != null &&
                !string.IsNullOrWhiteSpace(
                    x.Author.Name))
            .GroupBy(x => new
            {
                x.Author!.Id,
                x.Author.Name
            })
            .Select(g =>
                new SearchFacetItem
                {
                    Id =
                        g.Key.Id,

                    Name =
                        g.Key.Name,

                    Count =
                        g.Select(x => x.BookId)
                            .Distinct()
                            .Count()
                })
            .OrderByDescending(
                x => x.Count)
            .ThenBy(
                x => x.Name)
            .ToListAsync(
                cancellationToken);
    }


    private async Task<List<SearchFacetItem>>
     BuildPublisherFacetsAsync(
         IQueryable<Book> query,
         CancellationToken cancellationToken)
    {
        return await query
            .SelectMany(x => x.BookPublishers)
            .Where(x =>
                x.Publisher != null &&
                !string.IsNullOrWhiteSpace(
                    x.Publisher.Name))
            .GroupBy(x => new
            {
                x.Publisher!.Id,
                x.Publisher.Name
            })
            .Select(g =>
                new SearchFacetItem
                {
                    Id =
                        g.Key.Id,

                    Name =
                        g.Key.Name,

                    Count =
                        g.Select(x => x.BookId)
                            .Distinct()
                            .Count()
                })
            .OrderByDescending(
                x => x.Count)
            .ThenBy(
                x => x.Name)
            .ToListAsync(
                cancellationToken);
    }


    private async Task<List<SearchFacetItem>>
        BuildLanguageFacetsAsync(
            IQueryable<Book> query,
            CancellationToken cancellationToken)
    {
        return await query
            .Where(x =>
                !string.IsNullOrWhiteSpace(
                    x.Language))
            .Select(x =>
                x.Language!.Trim())
            .GroupBy(x => x)
            .Select(g =>
                new SearchFacetItem
                {
                    Id =
                        g.Key,

                    Name =
                        g.Key,

                    Count =
                        g.Count()
                })
            .OrderByDescending(
                x => x.Count)
            .ThenBy(
                x => x.Name)
            .ToListAsync(
                cancellationToken);
    }


    private async Task<List<SearchFacetItem>>
        BuildDocumentTypeFacetsAsync(
            IQueryable<Book> query,
            CancellationToken cancellationToken)
    {
        return await query
            .Where(x =>
                !string.IsNullOrWhiteSpace(
                    x.DocumentType))
            .Select(x =>
                x.DocumentType!.Trim())
            .GroupBy(x => x)
            .Select(g =>
                new SearchFacetItem
                {
                    Id =
                        g.Key,

                    Name =
                        g.Key,

                    Count =
                        g.Count()
                })
            .OrderByDescending(
                x => x.Count)
            .ThenBy(
                x => x.Name)
            .ToListAsync(
                cancellationToken);
    }



    // =====================================================
    // PERFORMANCE
    // =====================================================

    private static void CheckCancellation(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
    }
}