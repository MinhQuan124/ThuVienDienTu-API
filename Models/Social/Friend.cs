using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.Social
{
    [Index(nameof(UserId1), nameof(UserId2), IsUnique = true)]
    public class Friend
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string UserId1 { get; set; }

        [ForeignKey(nameof(UserId1))]
        public User User1 { get; set; }

        [Required]
        public string UserId2 { get; set; }

        [ForeignKey(nameof(UserId2))]
        public User User2 { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}