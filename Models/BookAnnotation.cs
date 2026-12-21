using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    public class BookAnnotation
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        /* ================= FK ================= */

        [Required]
        public string PageId { get; set; } = null!;

        [Required]
        public string UserId { get; set; } = null!;

        /* ================= HIGHLIGHT TEXT ================= */

        // Text được bôi (snapshot để hiển thị, search)
        [Required]
        [Column(TypeName = "nvarchar(max)")]
        public string SelectedText { get; set; } = null!;

        // Offset ký tự trong Page.Content (ổn định nhất)
        [Required]
        public int StartOffset { get; set; }

        [Required]
        public int EndOffset { get; set; }

        // Định vị DOM node (phòng trường hợp HTML phức tạp)
        [MaxLength(1000)]
        public string? StartContainerPath { get; set; }

        [MaxLength(1000)]
        public string? EndContainerPath { get; set; }

        /* ================= NOTE ================= */

        [MaxLength(2000)]
        public string? Note { get; set; }

        [MaxLength(20)]
        public string Color { get; set; } = "#fde047"; // default vàng

        /* ================= META ================= */

        [ConcurrencyCheck]
        public int Version { get; set; } = 1;

        public bool IsDeleted { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        /* ================= NAV ================= */

        [ForeignKey(nameof(PageId))]
        public Page Page { get; set; } = null!;

        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;
    }
}
