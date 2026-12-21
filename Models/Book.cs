
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ThuVienDienTuApi.Models.Forum;

namespace ThuVienDienTuApi.Models
{
    [Index(nameof(Title))]
    [Index(nameof(Isbn))]
    [Index(nameof(AuthorId))]
    [Index(nameof(CategoryId))]
    [Index(nameof(PublisherId))]
    [Index(nameof(PublishYear))]
    [Index(nameof(AccessionNumber), IsUnique = true)]
    [Index(nameof(Slug), IsUnique = true)]
    public class Book
    {
        // ============================================================
        // THÔNG TIN ĐỊNH DANH
        // ============================================================

        public string Id { get; set; } = Guid.NewGuid().ToString();

        // ============================================================
        // THÔNG TIN CƠ BẢN
        // ============================================================

        [Required(ErrorMessage = "Tiêu đề sách là bắt buộc")]
        [MinLength(1, ErrorMessage = "Tiêu đề sách không được để trống")]
        [MaxLength(500, ErrorMessage = "Tiêu đề sách không được vượt quá 500 ký tự")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn thể loại")]
        public string? CategoryId { get; set; }

        public Category? Category { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn nhà xuất bản")]
        public string? PublisherId { get; set; }
        // ============================================================
        // KHO LƯU TRỮ
        // ============================================================

        /// <summary>
        /// Kho lưu trữ đầu sách.
        /// Mỗi đầu sách thuộc tối đa một kho.
        /// Để nullable nhằm không ảnh hưởng dữ liệu sách hiện có.
        /// </summary>
        public string? WarehouseId { get; set; }

        public Warehouse? Warehouse { get; set; }
        public Publisher? Publisher { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn tác giả")]
        public string? AuthorId { get; set; }

        public Author? Author { get; set; }

        // ============================================================
        // THÔNG TIN THƯ MỤC
        // ============================================================

        /// <summary>
        /// ISBN của tài liệu.
        /// </summary>
        [MaxLength(50, ErrorMessage = "ISBN không được vượt quá 50 ký tự")]
        public string? Isbn { get; set; }

        /// <summary>
        /// Ngôn ngữ tài liệu.
        /// </summary>
        [MaxLength(100, ErrorMessage = "Ngôn ngữ không được vượt quá 100 ký tự")]
        public string? Language { get; set; } = "Tiếng Việt";

        /// <summary>
        /// Ngày phát hành.
        /// </summary>
        public DateTime? ReleaseDate { get; set; }

        /// <summary>
        /// Năm xuất bản.
        /// </summary>
        [Range(1800, 2100,
            ErrorMessage = "Năm xuất bản phải nằm trong khoảng từ 1800 đến 2100")]
        public int? PublishYear { get; set; }

        [MaxLength(255, ErrorMessage = "Nơi xuất bản không được vượt quá 255 ký tự")]
        public string? PlaceOfPublication { get; set; }

        [MaxLength(255, ErrorMessage = "Lần xuất bản không được vượt quá 255 ký tự")]
        public string? Edition { get; set; }

        // ============================================================
        // THÔNG TIN BIÊN MỤC BỔ SUNG
        // ============================================================

        /// <summary>
        /// Tùng thư / tên bộ sách.
        /// </summary>
        [MaxLength(500, ErrorMessage = "Tùng thư không được vượt quá 500 ký tự")]
        public string? SeriesTitle { get; set; }

        /// <summary>
        /// Số tập.
        /// Dùng string để hỗ trợ các cách ghi số tập khác nhau.
        /// </summary>
        [MaxLength(100, ErrorMessage = "Số tập không được vượt quá 100 ký tự")]
        public string? VolumeNumber { get; set; }

        /// <summary>
        /// Tên tập.
        /// </summary>
        [MaxLength(500, ErrorMessage = "Tên tập không được vượt quá 500 ký tự")]
        public string? VolumeTitle { get; set; }

        /// <summary>
        /// Thông tin bổ sung nhan đề.
        /// Ví dụ: tuyển tập, có minh họa, tài liệu hướng dẫn...
        /// </summary>
        [MaxLength(1000, ErrorMessage = "Thông tin bổ sung tên sách không được vượt quá 1000 ký tự")]
        public string? OtherTitleInformation { get; set; }

        // ============================================================
        // PHÂN LOẠI DDC
        // ============================================================

        [MaxLength(50, ErrorMessage = "Mã DDC không được vượt quá 50 ký tự")]
        public string? DeweyCode { get; set; }

        // ============================================================
        // TỪ KHÓA
        // ============================================================

        [MaxLength(2000, ErrorMessage = "Từ khóa không được vượt quá 2000 ký tự")]
        public string? Keywords { get; set; }

        // ============================================================
        // SỐ TRANG
        // ============================================================

        [Range(1, 1_000_000,
            ErrorMessage = "Tổng số trang phải từ 1 đến 1.000.000")]
        public int? TotalPages { get; set; }

        // ============================================================
        // GIỚI HẠN SỐ TRANG ĐỌC
        // ============================================================

        /// <summary>
        /// Bật/tắt giới hạn số trang được phép đọc.
        /// </summary>
        public bool IsPageLimitEnabled { get; set; } = false;

        /// <summary>
        /// Số trang tối đa được phép đọc.
        /// </summary>
        [Range(1, 1_000_000,
            ErrorMessage = "Số trang giới hạn phải từ 1 đến 1.000.000")]
        public int? MaxReadablePages { get; set; }

        // ============================================================
        // GIỚI HẠN NGƯỜI ĐỌC ĐỒNG THỜI
        // ============================================================

        /// <summary>
        /// Bật/tắt giới hạn số người đọc đồng thời cho đầu sách.
        /// Mặc định tắt để không ảnh hưởng các sách hiện có.
        /// </summary>
        public bool IsConcurrentReadLimitEnabled { get; set; } = false;

        /// <summary>
        /// Tổng số mã đọc được phép tạo cho đầu sách.
        /// Chỉ áp dụng khi IsConcurrentReadLimitEnabled = true.
        /// </summary>
        [Range(1, 100_000,
            ErrorMessage = "Số lượng mã đọc phải từ 1 đến 100.000")]
        public int? MaxConcurrentReaders { get; set; }

        /// <summary>
        /// Số ngày tối đa một bạn đọc được giữ phiên đọc tài liệu.
        /// Chỉ áp dụng khi IsConcurrentReadLimitEnabled = true.
        /// Khi hết hạn, hệ thống sẽ kết thúc phiên đọc và giải phóng lượt đọc.
        /// </summary>
        [Range(1, 365,
            ErrorMessage = "Thời hạn giữ lượt đọc phải từ 1 đến 365 ngày")]
        public int? ReadingDurationDays { get; set; }

        // ============================================================
        // MÔ TẢ VẬT LÝ
        // ============================================================

        [MaxLength(1000,
            ErrorMessage = "Mô tả vật lý không được vượt quá 1000 ký tự")]
        public string? PhysicalDescription { get; set; }

        // ============================================================
        // SỐ ĐĂNG KÝ CÁ BIỆT
        // ============================================================

        [MaxLength(50,
            ErrorMessage = "Số đăng ký cá biệt không được vượt quá 50 ký tự")]
        public string? AccessionNumber { get; set; }

        // ============================================================
        // KÝ HIỆU XẾP GIÁ
        // ============================================================

        [MaxLength(100,
            ErrorMessage = "Ký hiệu xếp giá không được vượt quá 100 ký tự")]
        public string? CallNumber { get; set; }

        // ============================================================
        // GIÁ KỆ SÁCH
        // ============================================================

        /// <summary>
        /// Vị trí vật lý của tài liệu trong kho.
        /// Ví dụ: Kho A - Kệ 03 - Tầng 2.
        /// Không phải giá tiền tài liệu.
        /// </summary>
        [MaxLength(255,
            ErrorMessage = "Giá kệ sách không được vượt quá 255 ký tự")]
        public string? ShelfLocation { get; set; }

        // ============================================================
        // CUTTER NUMBER
        // ============================================================

        [MaxLength(50,
            ErrorMessage = "Cutter Number không được vượt quá 50 ký tự")]
        public string? CutterNumber { get; set; }

        // ============================================================
        // LOẠI TÀI LIỆU
        // ============================================================

        [MaxLength(50,
            ErrorMessage = "Loại tài liệu không được vượt quá 50 ký tự")]
        public string? DocumentType { get; set; }

        // ============================================================
        // TÓM TẮT THƯ MỤC - MARC 520
        // ============================================================

        [Column(TypeName = "nvarchar(max)")]
        public string? Summary { get; set; }

        // ============================================================
        // THÔNG TIN LUẬN VĂN / LUẬN ÁN
        // ============================================================

        // [Column(TypeName = "nvarchar(max)")]
        // public string? ThesisInfo { get; set; }

        // ============================================================
        // THÔNG TIN HỆ THỐNG
        // ============================================================

        [MaxLength(50,
            ErrorMessage = "Dạng tài liệu không được vượt quá 50 ký tự")]
        public string Type { get; set; } = "ebook";

        [MaxLength(1000,
            ErrorMessage = "Đường dẫn ảnh không được vượt quá 1000 ký tự")]
        public string? Image { get; set; }

        [MaxLength(500,
            ErrorMessage = "Slug không được vượt quá 500 ký tự")]
        public string? Slug { get; set; }

        /// <summary>
        /// Tổng lượt xem.
        /// </summary>
        [Range(0, int.MaxValue,
            ErrorMessage = "Lượt xem không được nhỏ hơn 0")]
        public int Views { get; set; }

        /// <summary>
        /// Số bản lưu trữ vật lý.
        /// Không sử dụng trường này để giới hạn người đọc trực tuyến.
        /// </summary>
        [Range(1, 1_000_000,
            ErrorMessage = "Số bản lưu trữ phải từ 1 đến 1.000.000")]
        public int Quantity { get; set; } = 1;

        /// <summary>
        /// Tổng số lượt yêu thích.
        /// </summary>
        [Range(0, int.MaxValue,
            ErrorMessage = "Số lượt yêu thích không được nhỏ hơn 0")]
        public int FavoriteCount { get; set; } = 0;

        /// <summary>
        /// Điểm đánh giá trung bình.
        /// </summary>
        [Range(0, 5,
            ErrorMessage = "Điểm đánh giá phải từ 0 đến 5")]
        [Precision(3, 2)]
        public decimal AverageRating { get; set; } = 0;

        /// <summary>
        /// Tổng số lượt đánh giá.
        /// </summary>
        [Range(0, int.MaxValue,
            ErrorMessage = "Số lượt đánh giá không được nhỏ hơn 0")]
        public int RatingCount { get; set; } = 0;

        /// <summary>
        /// Mô tả tài liệu.
        /// </summary>
        [Column(TypeName = "nvarchar(max)")]
        public string? Description { get; set; }

        // ============================================================
        // SOFT DELETE
        // ============================================================

        public bool IsDeleted { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // ============================================================
        // NGƯỜI THÊM TÀI LIỆU
        // ============================================================

        /// <summary>
        /// ID tài khoản nhân viên đã thêm tài liệu.
        /// Lấy từ tài khoản đăng nhập, không nhận từ form.
        /// </summary>
        [MaxLength(450)]
        public string? CreatedByUserId { get; set; }

        /// <summary>
        /// Họ tên người thêm tại thời điểm tạo tài liệu.
        /// Lưu snapshot để không mất thông tin khi đổi tên tài khoản.
        /// </summary>
        [MaxLength(200)]
        public string? CreatedByName { get; set; }

        // ============================================================
        // NGƯỜI CHỈNH SỬA TÀI LIỆU
        // ============================================================

        [MaxLength(450)]
        public string? UpdatedByUserId { get; set; }

        [MaxLength(200)]
        public string? UpdatedByName { get; set; }


        public DateTime? UpdatedAt { get; set; }

        public DateTime? DeletedAt { get; set; }

        // ============================================================
        // RELATIONS
        // ============================================================

        public ICollection<Page> Pages { get; set; }
            = new List<Page>();

        public ICollection<BookRating> Ratings { get; set; }
            = new List<BookRating>();

        public ICollection<ForumTopic> ForumTopics { get; set; }
            = new List<ForumTopic>();

        /// <summary>
        /// Chủ đề thư viện - MARC 650.
        /// </summary>
        public ICollection<BookSubject> BookSubjects { get; set; }
            = new List<BookSubject>();

        public ICollection<MarcRecord> MarcRecords { get; set; }
            = new List<MarcRecord>();

        public ICollection<BookAuthor> BookAuthors { get; set; }
            = new List<BookAuthor>();

        public ICollection<BookCategory> BookCategories { get; set; }
            = new List<BookCategory>();

        public ICollection<BookPublisher> BookPublishers { get; set; }
            = new List<BookPublisher>();

        /// <summary>
        /// Danh sách mã đọc được tạo riêng cho đầu sách.
        /// </summary>
        public ICollection<BookReadingSlot> ReadingSlots { get; set; }
            = new List<BookReadingSlot>();

        // ============================================================
        // VIEW MODEL SUPPORT
        // ============================================================

        /// <summary>
        /// Danh sách trang được gửi từ form.
        /// Không lưu trực tiếp vào database.
        /// </summary>
        [NotMapped]
        [ValidateNever]
        [MinLength(1,
            ErrorMessage = "Sách phải có ít nhất một trang nội dung")]
        public List<Page>? BookPages { get; set; }

        [NotMapped]
        public int PageCount => Pages?.Count ?? 0;

        // ============================================================
        // CONCURRENCY
        // ============================================================

        /// <summary>
        /// Không bind trực tiếp từ client.
        /// </summary>
        [Timestamp]
        [ValidateNever]
        public byte[] RowVersion { get; set; } = default!;

        // ============================================================
        // FILE GỐC
        // ============================================================

        /// <summary>
        /// Đường dẫn tương đối tới file gốc.
        /// Ví dụ: Storage/Books/{BookId}/original.pdf
        /// </summary>
        public string? SourceFilePath { get; set; }

        /// <summary>
        /// Loại file gốc: pdf, docx, epub...
        /// </summary>
        public string? SourceFileType { get; set; }
    }
}
