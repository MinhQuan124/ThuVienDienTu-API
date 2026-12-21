using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Forum
{
    public class ForumCategory
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        // ===== BASIC INFO =====
        [Required]
        [MaxLength(100)]
        public string Name { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        // ===== SORT ORDER =====
        public int Order { get; set; } = 0;

        // ===== VISIBILITY =====
        // Ẩn khỏi user nhưng admin vẫn thấy
        public bool IsHidden { get; set; } = false;

        // Không cho tạo topic mới
        public bool IsLocked { get; set; } = false;

        // Soft delete
        public bool IsDeleted { get; set; } = false;

        // ===== TIME =====
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // ===== CATEGORY TREE =====
        public string? ParentId { get; set; }

        public ForumCategory? Parent { get; set; }

        public ICollection<ForumCategory> Children { get; set; }
            = new List<ForumCategory>();

        // ===== RELATIONS =====
        public ICollection<ForumTopic> Topics { get; set; }
            = new List<ForumTopic>();
    }
}