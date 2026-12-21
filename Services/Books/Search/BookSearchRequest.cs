namespace ThuVienDienTuApi.Services.Books.Search;

/// <summary>
/// Request tìm kiếm tài liệu.
/// </summary>
public sealed class BookSearchRequest
{
    // =====================================================
    // BASIC SEARCH
    // =====================================================

    /// <summary>
    /// Từ khóa tìm kiếm.
    /// </summary>
    public string Keyword { get; set; } = string.Empty;

    /// <summary>
    /// Chế độ tìm kiếm:
    /// all/title/author/subject/isbn/accession/ddc/callnumber/marc.
    /// </summary>
    public string Mode { get; set; } = "all";

    /// <summary>
    /// Trang hiện tại, bắt đầu từ 1.
    /// </summary>
    public int Page { get; set; } = 1;

    /// <summary>
    /// Số bản ghi mỗi trang.
    /// Service sẽ giới hạn số lượng tối đa.
    /// </summary>
    public int PageSize { get; set; } = 20;


    // =====================================================
    // ADVANCED SEARCH
    // =====================================================

    /// <summary>
    /// Tên tài liệu.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// Tên tác giả.
    /// </summary>
    public string? Author { get; set; }

    /// <summary>
    /// ID tác giả.
    /// </summary>
    public string? AuthorId { get; set; }

    /// <summary>
    /// Nhà xuất bản.
    /// </summary>
    public string? Publisher { get; set; }

    /// <summary>
    /// ID nhà xuất bản.
    /// </summary>
    public string? PublisherId { get; set; }

    /// <summary>
    /// ID thể loại.
    /// </summary>
    public string? CategoryId { get; set; }

    /// <summary>
    /// Chủ đề.
    /// </summary>
    public string? Subject { get; set; }

    /// <summary>
    /// ID chủ đề.
    /// </summary>
    public string? SubjectId { get; set; }

    /// <summary>
    /// ISBN.
    /// </summary>
    public string? Isbn { get; set; }

    /// <summary>
    /// Số đăng ký cá biệt / số ĐKCB.
    /// </summary>
    public string? AccessionNumber { get; set; }

    /// <summary>
    /// Mã DDC.
    /// </summary>
    public string? DeweyCode { get; set; }

    /// <summary>
    /// Ký hiệu xếp giá.
    /// </summary>
    public string? CallNumber { get; set; }


    // =====================================================
    // MARC SEARCH
    // =====================================================

    /// <summary>
    /// MARC Tag, ví dụ: 245, 100, 650.
    /// </summary>
    public string? MarcTag { get; set; }

    /// <summary>
    /// MARC Subfield code, ví dụ: a, b, c.
    /// </summary>
    public string? MarcCode { get; set; }

    /// <summary>
    /// Giá trị MARC cần tìm kiếm.
    /// </summary>
    public string? MarcValue { get; set; }


    // =====================================================
    // FILTERS
    // =====================================================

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

    /// <summary>
    /// Loại tài liệu:
    /// ebook / audiobook / physical.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// Loại hình tài liệu:
    /// Sách, Luận văn, Luận án, Báo, Tạp chí...
    /// </summary>
    public string? DocumentType { get; set; }

    /// <summary>
    /// Ngôn ngữ tài liệu.
    /// </summary>
    public string? Language { get; set; }

    /// <summary>
    /// Năm xuất bản từ.
    /// </summary>
    public int? FromYear { get; set; }

    /// <summary>
    /// Năm xuất bản đến.
    /// </summary>
    public int? ToYear { get; set; }


    // =====================================================
    // OPTIONS
    // =====================================================

    /// <summary>
    /// Có hỗ trợ highlight từ khóa hay không.
    /// </summary>
    public bool Highlight { get; set; } = true;

    /// <summary>
    /// Bao gồm tài liệu đã xóa.
    /// Chỉ được sử dụng từ phía Admin sau khi kiểm tra quyền.
    /// </summary>
    public bool IncludeDeleted { get; set; }


    // =====================================================
    // SORTING
    // =====================================================

    /// <summary>
    /// Thứ tự sắp xếp:
    /// relevance/title/title_desc/year/year_asc/views/rating/
    /// favorite/available/newest/oldest.
    /// </summary>
    public string Sort { get; set; } = "relevance";
}