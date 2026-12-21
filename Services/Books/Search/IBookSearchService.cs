namespace ThuVienDienTuApi.Services.Books.Search;

/// <summary>
/// Service tìm kiếm tài liệu.
/// </summary>
public interface IBookSearchService
{
    /// <summary>
    /// Tìm kiếm tài liệu theo từ khóa, trường dữ liệu,
    /// bộ lọc và cách sắp xếp.
    /// </summary>
    Task<BookSearchResponse> SearchAsync(
        BookSearchRequest request,
        CancellationToken cancellationToken = default);
}