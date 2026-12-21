namespace ThuVienDienTuApi.Models
{
    public enum ReactionType
    {
        Like = 1,
        Dislike = 2
    }

    public class CommentReaction
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string UserId { get; set; } = null!;
        public User User { get; set; } = null!;

        public string CommentId { get; set; } = null!;
        public Comment Comment { get; set; } = null!;

        public ReactionType Type { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
