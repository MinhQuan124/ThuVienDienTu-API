using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace ThuVienDienTuApi.Models
{
    [Index(nameof(SortOrder))]
    [Index(nameof(IsActive))]
    public class RentalPlan
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [StringLength(100)]
        public string Name { get; set; } // Ví dụ: Gói 3 ngày

        [Required]
        public int Coins { get; set; }   // Số xu phải trả

        [Required]
        public int Days { get; set; }    // Số ngày thuê

        public int? BonusDays { get; set; } // Thưởng thêm (ví dụ 7 ngày + 1 ngày free)

        public bool IsActive { get; set; } = true;

        public int SortOrder { get; set; } = 0; // Sắp xếp hiển thị

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}