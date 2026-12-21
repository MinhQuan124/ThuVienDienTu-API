namespace ThuVienDienTuApi.Models.DTOs.Borrow
{
    public class BookStatusDto
    {
        public bool IsReading { get; set; }

        public bool IsBorrowed { get; set; }

        public string? BorrowId { get; set; }

        public DateTime? BorrowDueDate { get; set; }

        public bool IsRented { get; set; }

        public int LastPage { get; set; }

        public DateTime? ExpiredAt { get; set; }
    }
}