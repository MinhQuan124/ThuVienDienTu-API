namespace ThuVienDienTuApi.Models.DTOs
{
    public class ReportTargetViewModel
    {
        public string Type { get; set; } = string.Empty;

        public string Id { get; set; } = string.Empty;

        public string? Content { get; set; }

        public string? UserId { get; set; }

        public DateTime CreatedAt { get; set; }

        public int? PageNumber { get; set; }

        public int? Rating { get; set; }

        public string? Review { get; set; }

        public bool? IsHidden { get; set; }
    }
}