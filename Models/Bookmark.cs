namespace ThuVienDienTuApi.Models
{
    public class Bookmark
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string UserId { get; set; } = null!;
        public User User { get; set; } = null!;

        public string BookId { get; set; } = null!;
        public Book Book { get; set; } = null!;

        public int PageNumber { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
