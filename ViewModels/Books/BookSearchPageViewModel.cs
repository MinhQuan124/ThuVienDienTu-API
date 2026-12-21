
using ThuVienDienTuApi.Services.Books.Search;

namespace ThuVienDienTuApi.ViewModels.Books;

/// <summary>
/// ViewModel phục vụ trang tìm kiếm tài liệu.
/// Đồng bộ với BookSearchRequest.
/// </summary>
public class BookSearchPageViewModel
{
    // =====================================================
    // BASIC SEARCH
    // =====================================================

    public string Keyword { get; set; } = string.Empty;

    public string Mode { get; set; } = "all";

    // =====================================================
    // PAGINATION
    // =====================================================

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public int Total { get; set; }

    public int TotalPages =>
        PageSize > 0 && Total > 0
            ? (int)Math.Ceiling((double)Total / PageSize)
            : 0;

    // =====================================================
    // RESULT
    // =====================================================

    public List<BookSearchResult> Items { get; set; } = new();

    // =====================================================
    // BIBLIOGRAPHIC INFORMATION
    // =====================================================

    public string? Title { get; set; }

    public string? Author { get; set; }

    public string? AuthorId { get; set; }

    public string? Publisher { get; set; }

    public string? PublisherId { get; set; }

    public string? Category { get; set; }

    public string? CategoryId { get; set; }

    public string? Subject { get; set; }

    public string? SubjectId { get; set; }

    // =====================================================
    // IDENTIFICATION
    // =====================================================

    public string? Isbn { get; set; }

    public string? AccessionNumber { get; set; }

    public string? DeweyCode { get; set; }

    public string? CallNumber { get; set; }

    // =====================================================
    // MARC21
    // =====================================================

    public string? MarcTag { get; set; }

    public string? MarcCode { get; set; }

    public string? MarcValue { get; set; }

    // =====================================================
    // PUBLICATION
    // =====================================================

    public int? FromYear { get; set; }

    public int? ToYear { get; set; }

    public string? Language { get; set; }

    // =====================================================
    // DOCUMENT FILTERS
    // =====================================================

    /// <summary>
    /// ebook / audiobook / physical
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// Sách, Luận văn, Luận án, Báo, Tạp chí...
    /// </summary>
    public string? DocumentType { get; set; }

    /// <summary>
    /// Chỉ hiển thị tài liệu còn trong kho.
    /// </summary>
    public bool OnlyAvailable { get; set; }

    /// <summary>
    /// Chỉ hiển thị tài liệu đã hết trong kho.
    /// </summary>
    public bool OnlyUnavailable { get; set; }

    /// <summary>
    /// Chỉ hiển thị Ebook / Audiobook.
    /// </summary>
    public bool OnlyOnline { get; set; }

    // =====================================================
    // OPTIONS
    // =====================================================

    public bool Highlight { get; set; } = true;

    /// <summary>
    /// Chỉ sử dụng sau khi Controller kiểm tra quyền Admin.
    /// </summary>
    public bool IncludeDeleted { get; set; }

    // =====================================================
    // SORTING
    // =====================================================

    public string Sort { get; set; } = "relevance";

    // =====================================================
    // DISPLAY
    // =====================================================

    /// <summary>
    /// Kiểm tra có điều kiện tìm kiếm nâng cao hay không.
    /// Dùng để hiển thị trạng thái bộ lọc trên giao diện.
    /// </summary>
    public bool HasAdvancedCondition =>
        !string.IsNullOrWhiteSpace(Title)
        || !string.IsNullOrWhiteSpace(Author)
        || !string.IsNullOrWhiteSpace(AuthorId)
        || !string.IsNullOrWhiteSpace(Publisher)
        || !string.IsNullOrWhiteSpace(PublisherId)
        || !string.IsNullOrWhiteSpace(Category)
        || !string.IsNullOrWhiteSpace(CategoryId)
        || !string.IsNullOrWhiteSpace(Subject)
        || !string.IsNullOrWhiteSpace(SubjectId)
        || !string.IsNullOrWhiteSpace(Isbn)
        || !string.IsNullOrWhiteSpace(AccessionNumber)
        || !string.IsNullOrWhiteSpace(DeweyCode)
        || !string.IsNullOrWhiteSpace(CallNumber)
        || !string.IsNullOrWhiteSpace(MarcTag)
        || !string.IsNullOrWhiteSpace(MarcCode)
        || !string.IsNullOrWhiteSpace(MarcValue)
        || !string.IsNullOrWhiteSpace(Language)
        || !string.IsNullOrWhiteSpace(Type)
        || !string.IsNullOrWhiteSpace(DocumentType)
        || FromYear.HasValue
        || ToYear.HasValue
        || OnlyAvailable
        || OnlyUnavailable
        || OnlyOnline;
}
