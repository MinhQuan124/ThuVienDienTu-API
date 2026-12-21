namespace ThuVienDienTuApi.Services.Books.Search;

/// <summary>
/// Một kết quả tài liệu sau khi tìm kiếm.
/// </summary>
public sealed class BookSearchResult
{
    // =====================================================
    // IDENTIFIER
    // =====================================================

    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Slug mở trang chi tiết tài liệu.
    /// </summary>
    public string Slug { get; set; } = string.Empty;


    // =====================================================
    // BASIC INFORMATION
    // =====================================================

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Publisher { get; set; } = string.Empty;

    public string? Subject { get; set; }

    /// <summary>
    /// ebook | audiobook | physical
    /// </summary>
    public string Type { get; set; } = "ebook";

    /// <summary>
    /// Sách, Luận văn, Luận án, Báo, Tạp chí...
    /// </summary>
    public string? DocumentType { get; set; }


    // =====================================================
    // DESCRIPTION
    // =====================================================

    public string? Description { get; set; }

    /// <summary>
    /// Tóm tắt thư mục, thường tương ứng MARC 520.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// Đường dẫn ảnh bìa.
    /// </summary>
    public string? Image { get; set; }


    // =====================================================
    // LIBRARY INFORMATION
    // =====================================================

    public string? Isbn { get; set; }

    public string? DeweyCode { get; set; }

    public string? CallNumber { get; set; }

    public string? AccessionNumber { get; set; }

    public int? PublishYear { get; set; }


    // =====================================================
    // STATISTICS
    // =====================================================

    public int Views { get; set; }

    public int FavoriteCount { get; set; }

    public decimal AverageRating { get; set; }

    public int RatingCount { get; set; }


    // =====================================================
    // AVAILABILITY
    // =====================================================

    public int Quantity { get; set; }

    /// <summary>
    /// Còn tài liệu trong kho.
    /// </summary>
    public bool IsAvailable => Quantity > 0;
}