using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models.Membership
{
    [Index(nameof(UserId))]
    [Index(nameof(IsActive))]
    [Index(nameof(ExpireDate))]
    [Index(nameof(UserId), nameof(IsActive))]

    public class UserMembership
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string UserId { get; set; } = string.Empty;

        public User User { get; set; } = null!;

        [Required]
        public string PlanId { get; set; } = string.Empty;

        public MembershipPlan Plan { get; set; } = null!;

        public DateTime StartDate { get; set; }

        public DateTime ExpireDate { get; set; }

        public bool IsActive { get; set; } = true;

        public bool AutoRenew { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /*
        ======================
        🔥 NEW (QUOTA CYCLE)
        ======================
        */

        // lần reset quota gần nhất
        public DateTime LastQuotaResetAt { get; set; }

        // bắt đầu chu kỳ hiện tại (optional nhưng rất hữu ích)
        public DateTime CurrentCycleStart { get; set; }
    }
}