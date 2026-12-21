using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    [Index(nameof(UserId), nameof(BookId))]
    [Index(nameof(UserId), nameof(IsActive))]
    public class BookRental
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string UserId { get; set; }

        [Required]
        public string BookId { get; set; }

        public DateTime StartDate { get; set; } = DateTime.UtcNow;

        public DateTime ExpireDate { get; set; }

        public bool IsActive { get; set; } = true;

        public int CoinsPaid { get; set; }

        [ForeignKey("UserId")]
        public User User { get; set; }

        [ForeignKey("BookId")]
        public Book Book { get; set; }
    }
}