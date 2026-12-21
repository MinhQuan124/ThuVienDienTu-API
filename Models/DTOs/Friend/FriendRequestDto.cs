namespace ThuVienDienTuApi.Models.DTOs.Friend
{
    public class FriendRequestDto
    {
        public string Id { get; set; } = null!;

        public string SenderId { get; set; } = null!;

        public string FullName { get; set; } = null!;

        public string? Avatar { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}