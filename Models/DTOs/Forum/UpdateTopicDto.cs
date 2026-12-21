namespace ThuVienDienTuApi.Models.DTOs.Forum
{
    public class UpdateTopicDto
    {
        public string Title { get; set; } = null!;
        public string? Content { get; set; }
    }
}