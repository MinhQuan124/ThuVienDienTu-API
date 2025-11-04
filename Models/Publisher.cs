using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    public class Publisher
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Name { get; set; } = null!;
        public string? Address { get; set; }

        // Một nhà xuất bản có thể có nhiều sách
        public ICollection<Book> Books { get; set; } = new List<Book>();

        [DataType(DataType.DateTime)]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [DataType(DataType.DateTime)]
        public DateTime? UpdatedAt { get; set; }
    }
}
