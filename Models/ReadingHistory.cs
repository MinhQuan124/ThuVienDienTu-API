namespace ThuVienDienTuApi.Models
{
    public class ReadingHistory
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public string UserId { get; set; }
        public string BookId { get; set; }

        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public int LastPage { get; set; }

        public User User { get; set; }
        public Book Book { get; set; }
    }
}
