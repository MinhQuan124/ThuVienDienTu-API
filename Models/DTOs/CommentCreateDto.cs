namespace ThuVienDienTuApi.Models.DTOs
{
    public class CommentCreateDto
    {
        public string Content { get; set; } = null!;
        public string BookId { get; set; } = null!;
        public string? ParentId { get; set; }
    }
}
