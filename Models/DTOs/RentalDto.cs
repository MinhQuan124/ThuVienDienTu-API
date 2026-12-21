namespace ThuVienDienTuApi.Models.DTOs
{
    public class RentalDto
    {
        public string BookId { get; set; }
        public string BookTitle { get; set; }
        public string? Image { get; set; }
        public DateTime ExpireDate { get; set; }
        public DateTime StartDate { get; set; }
    }
}
