namespace ThuVienDienTuApi.Models.DTOs
{
    public class ResolveReportDto
    {
        // resolved / rejected
        public string Status { get; set; }

        public string? AdminNote { get; set; }
    }
}