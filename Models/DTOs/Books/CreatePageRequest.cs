namespace ThuVienDienTuApi.Models.DTOs.Books
{
    public class CreatePageRequest
    {
        public int PageNumber { get; set; }

        public string? Title { get; set; }

        public string? Content { get; set; }
    }
}