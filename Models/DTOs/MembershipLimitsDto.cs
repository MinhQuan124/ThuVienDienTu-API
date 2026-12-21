namespace ThuVienDienTuApi.Models.DTOs
{
    public class MembershipLimitsDto
    {
        public string PlanName { get; set; }

        public int MaxFriends { get; set; }

        public int MaxConcurrentReading { get; set; }

        public int MaxTopicsPerWeek { get; set; }

        public bool AllowVipBooks { get; set; }

        public bool IsExpired { get; set; }
    }
}