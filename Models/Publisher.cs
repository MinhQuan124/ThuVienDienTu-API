using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    public class Publisher
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required(ErrorMessage = "Tên nhà xuất bản là bắt buộc.")]
        [MaxLength(255, ErrorMessage = "Tên nhà xuất bản không được vượt quá 255 ký tự.")]
        public string Name { get; set; } = string.Empty;

        [MaxLength(50, ErrorMessage = "Mã nhà xuất bản không được vượt quá 50 ký tự.")]
        public string? Code { get; set; }

        [MaxLength(500, ErrorMessage = "Địa chỉ không được vượt quá 500 ký tự.")]
        public string? Address { get; set; }

        [MaxLength(100, ErrorMessage = "Tỉnh/thành phố không được vượt quá 100 ký tự.")]
        public string? City { get; set; }

        [MaxLength(100, ErrorMessage = "Quốc gia không được vượt quá 100 ký tự.")]
        public string? Country { get; set; }

        [MaxLength(255, ErrorMessage = "Website không được vượt quá 255 ký tự.")]
        public string? Website { get; set; }

        // Một nhà xuất bản có thể có nhiều tài liệu
        public ICollection<Book> Books { get; set; } = new List<Book>();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}