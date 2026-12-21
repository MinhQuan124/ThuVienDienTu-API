using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    /// <summary>
    /// Thông tin tác giả của tài liệu trong thư viện.
    /// </summary>
    public class Author
    {
        /// <summary>
        /// Khóa chính của tác giả.
        /// </summary>
        public string Id { get; set; } =
            Guid.NewGuid().ToString();


        /// <summary>
        /// Tên chính thức của tác giả.
        /// </summary>
        [Required(ErrorMessage = "Tên tác giả là bắt buộc.")]
        [MaxLength(255, ErrorMessage = "Tên tác giả không được vượt quá 255 ký tự.")]
        public string Name { get; set; } =
            string.Empty;


        /// <summary>
        /// Tên khác, bút danh hoặc tên gọi khác của tác giả.
        /// </summary>
        [MaxLength(
            500,
            ErrorMessage = "Tên khác không được vượt quá 500 ký tự.")]
        public string? AlternativeName { get; set; }


        /// <summary>
        /// Tiểu sử hoặc thông tin giới thiệu về tác giả.
        /// </summary>
        public string? Bio { get; set; }


        /// <summary>
        /// Năm sinh của tác giả.
        ///
        /// Dùng string để hỗ trợ các trường hợp dữ liệu
        /// không xác định chính xác năm hoặc có cách ghi đặc biệt.
        /// </summary>
        public string? BirthYear { get; set; }


        /// <summary>
        /// Năm mất của tác giả.
        ///
        /// Dùng string để hỗ trợ các trường hợp dữ liệu
        /// không xác định chính xác năm hoặc có cách ghi đặc biệt.
        /// </summary>
        public string? DeathYear { get; set; }


        /// <summary>
        /// Quốc tịch của tác giả.
        /// </summary>
        [MaxLength(
            200,
            ErrorMessage = "Quốc tịch không được vượt quá 200 ký tự.")]
        public string? Nationality { get; set; }


        /// <summary>
        /// Đường dẫn ảnh đại diện của tác giả.
        ///
        /// Ví dụ:
        /// /uploads/authors/abc.jpg
        /// </summary>
        public string? Avatar { get; set; }


        /// <summary>
        /// Slug dùng cho URL thân thiện.
        ///
        /// Ví dụ:
        /// nguyen-duy-can
        /// </summary>
        public string Slug { get; set; } =
            string.Empty;


        /// <summary>
        /// Danh sách tài liệu của tác giả.
        /// </summary>
        public ICollection<Book> Books { get; set; } =
            new List<Book>();


        /// <summary>
        /// Thời điểm tạo bản ghi.
        /// Lưu theo UTC.
        /// </summary>
        public DateTime CreatedAt { get; set; } =
            DateTime.UtcNow;


        /// <summary>
        /// Thời điểm cập nhật gần nhất.
        /// Lưu theo UTC.
        /// </summary>
        public DateTime? UpdatedAt { get; set; }
    }
}