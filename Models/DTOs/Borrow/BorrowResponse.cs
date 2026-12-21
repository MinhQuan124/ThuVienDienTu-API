using ThuVienDienTuApi.Models.Enums;

namespace ThuVienDienTuApi.Models.DTO.Borrow
{
    public class BorrowResponse
    {
        public string BorrowId { get; set; }

        public string BookId { get; set; }

        public string Title { get; set; }

        public BorrowStatus Status { get; set; }

        public DateTime? BorrowDate { get; set; }

        public DateTime? DueDate { get; set; }

        public int? QueuePosition { get; set; }

        public int RemainingDays =>
            DueDate == null
            ? 0
            : (int)(DueDate.Value - DateTime.UtcNow).TotalDays;
    }
}