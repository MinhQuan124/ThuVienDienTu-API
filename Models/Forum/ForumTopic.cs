using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Forum
{
    public class ForumTopic
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        public string Title { get; set; }

        public string UserId { get; set; }
        public User? User { get; set; }

        public string CategoryId { get; set; }
        public ForumCategory? Category { get; set; }

        public string? BookId { get; set; }
        public Book? Book { get; set; }

        public int Views { get; set; } = 0;
        public int ReplyCount { get; set; } = 0;
        public int LikeCount { get; set; } = 0;

        public bool IsPinned { get; set; } = false;
        public bool IsLocked { get; set; } = false;
        public bool IsDeleted { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public ICollection<ForumPost> Posts { get; set; }
            = new List<ForumPost>();

        public ICollection<ForumTopicTag> TopicTags { get; set; }
            = new List<ForumTopicTag>();
    }
}
