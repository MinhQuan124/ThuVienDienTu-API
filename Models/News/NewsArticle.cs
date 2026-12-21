
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.News
{
    public class NewsArticle
    {
        [Key]
        [MaxLength(36)]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [MaxLength(300)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(350)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Summary { get; set; }

        [Required]
        public string Content { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? ThumbnailUrl { get; set; }

        [Required]
        [MaxLength(36)]
        public string CategoryId { get; set; } = string.Empty;

        public NewsCategory? Category { get; set; }

        public NewsArticleStatus Status { get; set; }
            = NewsArticleStatus.Draft;

        public bool IsFeatured { get; set; }

        // Giữ độ dài phù hợp với User.Id hiện tại.
        [MaxLength(450)]
        public string? AuthorId { get; set; }

        [MaxLength(450)]
        public string? PublishedBy { get; set; }

        public DateTime? PublishedAt { get; set; }

        public long ViewCount { get; set; }

        [MaxLength(300)]
        public string? MetaTitle { get; set; }

        [MaxLength(500)]
        public string? MetaDescription { get; set; }

        public bool IsDeleted { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public DateTime? DeletedAt { get; set; }
    }
}
