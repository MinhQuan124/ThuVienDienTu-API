using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    public class Subject
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required(ErrorMessage = "Tên chủ đề không được để trống.")]
        [MaxLength(
            255,
            ErrorMessage = "Tên chủ đề không được vượt quá 255 ký tự."
        )]
        public string Name { get; set; } = string.Empty;

        [MaxLength(
            1000,
            ErrorMessage = "Mô tả không được vượt quá 1000 ký tự."
        )]
        public string? Description { get; set; }

        // Mã chủ đề
        [MaxLength(
            50,
            ErrorMessage = "Mã chủ đề không được vượt quá 50 ký tự."
        )]
        public string? Code { get; set; }

        // Xóa mềm
        public bool IsDeleted { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        // Quan hệ nhiều-nhiều giữa Chủ đề và Tài liệu
        public ICollection<BookSubject> BookSubjects { get; set; }
            = new List<BookSubject>();
    }
}