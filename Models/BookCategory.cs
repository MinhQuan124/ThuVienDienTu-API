namespace ThuVienDienTuApi.Models
{
    public class BookCategory
    {
        public string BookId { get; set; } = null!;
        public Book Book { get; set; } = null!;

        public string CategoryId { get; set; } = null!;
        public Category Category { get; set; } = null!;
    }
}