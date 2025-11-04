using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    public class Author
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required(ErrorMessage = "Tên tác giả không được để trống")]
        public string Name { get; set; } = null!;

        public string? Bio { get; set; }

        public ICollection<Book> Books { get; set; } = new List<Book>();

        [DataType(DataType.DateTime)]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [DataType(DataType.DateTime)]
        public DateTime? UpdatedAt { get; set; }
    }
}
