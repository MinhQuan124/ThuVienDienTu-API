namespace ThuVienDienTuApi.Models
{
    public class Rating
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string UserId { get; set; } = null!;
        public User User { get; set; } = null!;

        public string BookId { get; set; } = null!;
        public Book Book { get; set; } = null!;

        public int Stars { get; set; } // từ 1 đến 5
        public string? Review { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
