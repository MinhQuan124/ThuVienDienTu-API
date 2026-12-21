namespace ThuVienDienTuApi.Models
{
    /// <summary>
    /// Bảng liên kết nhiều-nhiều giữa Book và Subject
    /// </summary>
    public class BookSubject
    {
        public string BookId { get; set; } = null!;

        public Book Book { get; set; } = null!;

        public string SubjectId { get; set; } = null!;

        public Subject Subject { get; set; } = null!;
    }
}