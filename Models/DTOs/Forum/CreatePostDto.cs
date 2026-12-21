namespace ThuVienDienTuApi.Models.DTOs.Forum
{
    public class CreatePostDto
    {
        public string TopicId { get; set; }
        public string Content { get; set; }
        public string? ParentId { get; set; }
    }
}
