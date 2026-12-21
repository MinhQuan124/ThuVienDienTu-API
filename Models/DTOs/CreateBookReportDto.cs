namespace ThuVienDienTuApi.Models.DTOs
{
    public class CreateBookReportDto
    {
        public string BookId { get; set; }
        public int? PageNumber { get; set; }
        public string Content { get; set; }
    }
}