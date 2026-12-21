using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    [Index(nameof(UserId))]
    [Index(nameof(CreatedAt))]
    public class CoinTransaction
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string UserId { get; set; }

        public int Amount { get; set; } // +10000, -2000

        [Required]
        [StringLength(50)]
        public string Type { get; set; }
        // RegisterBonus / RentBook / AdminAdjust / Refund

        public string? ReferenceId { get; set; } // rentalId nếu có

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [ForeignKey("UserId")]
        public User User { get; set; }
    }
}