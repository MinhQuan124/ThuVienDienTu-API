namespace ThuVienDienTuApi.Models
{
    public class Report
    {
        public int Id { get; set; }

        public string UserId { get; set; } = null!;

        public string TargetType { get; set; } = null!;

        public string TargetId { get; set; } = null!;
        public int? PageNumber { get; set; }
        public string Reason { get; set; } = null!;

        public string? Description { get; set; }

        public string Status { get; set; } = "pending";

        public string? AdminNote { get; set; }

        public bool IsResolved { get; set; }

        public string? ResolvedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ResolvedAt { get; set; }
    }
}