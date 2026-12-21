using ThuVienDienTuApi.Models.Search;

namespace ThuVienDienTuApi.Services.Books.Search;

/// <summary>
/// Kết quả trả về của chức năng tìm kiếm tài liệu.
/// </summary>
public sealed class BookSearchResponse
{
    /// <summary>
    /// Trang hiện tại.
    /// </summary>
    public int Page { get; set; }

    /// <summary>
    /// Số bản ghi mỗi trang.
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Tổng số bản ghi tìm được.
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// Tổng số trang.
    /// </summary>
    public int TotalPages { get; set; }

    /// <summary>
    /// Facet phục vụ bộ lọc tìm kiếm.
    /// </summary>
    public SearchFacetResponse Facets { get; set; } = new();

    /// <summary>
    /// Danh sách kết quả.
    /// </summary>
    public List<BookSearchResult> Items { get; set; } = new();
}