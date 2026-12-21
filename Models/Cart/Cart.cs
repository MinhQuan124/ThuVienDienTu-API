using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Models.Cart
{
    [Index(nameof(UserId))]
    public class Cart
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = null!;

        public bool IsCheckedOut { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<CartItem> Items { get; set; } = new List<CartItem>();

        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;
    }
}