using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    public class BookNote
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public string BookId { get; set; } = null!;

        [Required]
        public string UserId { get; set; } = null!;

        [Required]
        public int PageNumber { get; set; }

        [Required]
        public int StartOffset { get; set; }

        [Required]
        public int EndOffset { get; set; }

        public string? SelectedText { get; set; }

        public string? Prefix { get; set; }
        public string? Suffix { get; set; }

        [Required]
        [MaxLength(64)]
        public string HighlightKey { get; set; } = Guid.NewGuid().ToString("N");

        [Required]
        [MaxLength(20)]
        public string Color { get; set; } = "#fde047";

        public string? Content { get; set; }

        public bool IsDeleted { get; set; } = false;

        [Required]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}
