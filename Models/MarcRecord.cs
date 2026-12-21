using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    [Index(nameof(BookId))]
    [Index(nameof(Tag))]
    [Index(nameof(BookId), nameof(SortOrder))]
    public class MarcRecord
    {
        [Key]
        public string Id { get; set; }
            = Guid.NewGuid().ToString();

        [Required]
        public string BookId { get; set; } = null!;

        [ForeignKey(nameof(BookId))]
        public Book Book { get; set; } = null!;

        [Required]
        [MaxLength(10)]
        public string Tag { get; set; } = null!;

        [MaxLength(1)]
        public string? Indicator1 { get; set; }

        [MaxLength(1)]
        public string? Indicator2 { get; set; }

        public int SortOrder { get; set; }

        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;

        // QUAN TRỌNG:
        // Đây phải là navigation property của EF Core
        public ICollection<MarcSubfield> Subfields { get; set; }
     = new List<MarcSubfield>();
    }
}