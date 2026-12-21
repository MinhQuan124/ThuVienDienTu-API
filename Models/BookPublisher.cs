namespace ThuVienDienTuApi.Models
{
    public class BookPublisher
    {
        public string BookId { get; set; } = null!;

        public string PublisherId { get; set; } = null!;

        public Book Book { get; set; } = null!;

        public Publisher Publisher { get; set; } = null!;
    }
}