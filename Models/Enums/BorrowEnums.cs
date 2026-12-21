namespace ThuVienDienTuApi.Models.Enums
{
    public enum BorrowStatus
    {
        Reserved = 1,
        Borrowed = 2,
        Returned = 3,
        Late = 4,
        Cancelled = 5
    }

    public enum BookFormat
    {
        Ebook = 1,
        Audiobook = 2,
        Physical = 3
    }
}