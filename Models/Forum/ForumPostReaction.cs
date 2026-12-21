   namespace ThuVienDienTuApi.Models.Forum
{
    public class ForumPostReaction
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public string PostId { get; set; }
        public ForumPost Post { get; set; }

        public string UserId { get; set; }
        public User User { get; set; }

        public string Type { get; set; } = "Like";
        // Like / Love / Haha / ...

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
