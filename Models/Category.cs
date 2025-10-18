namespace ThuVienDienTuApi.Models
{
    public class Category
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = null!;
        public string? Description { get; set; }

        // Một thể loại có thể có nhiều sách
        public ICollection<Book> Books { get; set; } = new List<Book>();
    }
}
