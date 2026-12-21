using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Membership
{
    public class MembershipPlan
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required, MaxLength(100)]
        public string Name { get; set; } = null!;

        [Required, MaxLength(50)]
        public string PlanCode { get; set; } = null!;

        [Required, MaxLength(50)]
        public string Type { get; set; } = "Individual";

        public int Price { get; set; }

        // 🔥 nullable đúng với DB
        public string? Description { get; set; }

        public string? BadgeColor { get; set; }

        public string? Icon { get; set; }

        public int SortOrder { get; set; }

        public int MaxBooksPerMonth { get; set; }

        public int MaxConcurrentReading { get; set; } = 1;

        public bool AllowVipBooks { get; set; }

        public int MaxFriends { get; set; }

        public int MaxTopicsPerWeek { get; set; }

        public bool AllowGroupChat { get; set; }

        public int MonthlyCoins { get; set; }

        public bool PrioritySupport { get; set; }

        public bool AllowExclusiveEvents { get; set; }

        public string? OrganizationId { get; set; }

        public bool IsActive { get; set; } = true;
        public int DurationDays { get; set; } // số ngày hiệu lực của gói

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<UserMembership> Memberships { get; set; } = new List<UserMembership>();

        // Borrow
        public int MaxPhysicalBooks { get; set; }

        public int MaxBorrowDays { get; set; }

        public bool AllowPhysicalBooks { get; set; }

        public int MaxReservations { get; set; }
        public int Rank { get; set; }
    }

}