namespace ThuVienDienTuApi.Models.DTO.Borrow
{
    public class BorrowRequest
    {
        public string BookId { get; set; }

        /*
        ebook | physical
        */

        public string Format { get; set; } = "ebook";
    }
}