namespace ThuVienDienTuApi.Models.DTOs
{
    public class CreateReportDto
    {
        public string TargetType { get; set; } = null!;
        public string TargetId { get; set; } = null!;
        public string Reason { get; set; } = null!;
        public string? Description { get; set; }

        public int? PageNumber { get; set; }   
    }
}