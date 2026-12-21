
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    public sealed class SitePage
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Summary { get; set; }

        // HTML được tạo từ trình soạn thảo Quill.
        public string Content { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? MetaTitle { get; set; }

        [MaxLength(1000)]
        public string? MetaDescription { get; set; }

        public bool IsPublished { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? PublishedAt { get; set; }

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }
    }
}
