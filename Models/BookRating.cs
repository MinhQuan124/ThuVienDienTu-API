using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    public class BookRating
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string BookId { get; set; } = null!;

        public Book Book { get; set; } = null!;

        [Required]
        public string UserId { get; set; } = null!;

        public User User { get; set; } = null!;

        [Range(1, 5)]
        public int Rating { get; set; }

        [MaxLength(1000)]
        public string? Review { get; set; }

        // moderation
        public bool IsHidden { get; set; } = false;
        public bool IsDeleted { get; set; } = false;

        // helpful votes
        public int HelpfulCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}