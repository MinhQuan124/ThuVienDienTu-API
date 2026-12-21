namespace ThuVienDienTuApi.Models
{
    public class Comment
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string UserId { get; set; } = null!;
        public User User { get; set; } = null!;
        public string BookId { get; set; } = null!;
        public Book Book { get; set; } = null!;
        public string Content { get; set; } = null!;
        public bool IsEdited { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public string? ParentId { get; set; }
        public Comment? Parent { get; set; }
        public List<Comment> Replies { get; set; } = new();

        // navigation to reactions
        public List<CommentReaction> Reactions { get; set; } = new();
    }
}
