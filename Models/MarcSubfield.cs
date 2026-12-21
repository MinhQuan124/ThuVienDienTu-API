using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    [Index(nameof(MarcRecordId))]
    [Index(nameof(MarcRecordId), nameof(SortOrder))]
    public class MarcSubfield
    {
        [Key]
        public string Id { get; set; }
            = Guid.NewGuid().ToString();

        [Required]
        public string MarcRecordId { get; set; } = null!;

        [ForeignKey(nameof(MarcRecordId))]
        public MarcRecord MarcRecord { get; set; } = null!;

        [Required]
        [MaxLength(1)]
        public string Code { get; set; } = null!;

        [Required]
        [Column(TypeName = "nvarchar(max)")]
        public string Value { get; set; } = null!;

        public int SortOrder { get; set; }

        public DateTime CreatedAt { get; set; }
            = DateTime.UtcNow;
    }
}