namespace ThuVienDienTuApi.Models
{
    public class BookAuthor
    {
        public string BookId { get; set; } = null!;

        public string AuthorId { get; set; } = null!;

        public Book Book { get; set; } = null!;

        public Author Author { get; set; } = null!;
    }
}