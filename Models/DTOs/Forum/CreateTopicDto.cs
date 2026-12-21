namespace ThuVienDienTuApi.Models.DTOs.Forum
{
    public class CreateTopicDto
    {
        public string Title { get; set; }
        public string CategoryId { get; set; }
        public string? BookId { get; set; }
        public string Content { get; set; }
    }
}
