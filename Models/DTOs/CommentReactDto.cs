namespace ThuVienDienTuApi.Models.DTOs
{
    public class CommentReactDto
    {
        public string CommentId { get; set; } = null!;
        public ReactionType? Type { get; set; }
    }

}
