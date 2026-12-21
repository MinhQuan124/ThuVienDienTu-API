using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Services.Interfaces
{
    public interface IBorrowService
    {
        Task<BookBorrow> BorrowBook(
            string userId,
            string bookId,
            string format);   // FIX

        Task<BookBorrow> ReserveBook(
            string userId,
            string bookId);

        Task ReturnBook(
            string userId,
            string borrowId);

        Task<List<BookBorrow>> GetUserBorrows(
            string userId);

        Task<BookBorrow?> GetUserReservation(
    string userId,
    string bookId);

        Task CancelReservation(
    string userId,
    string borrowId);
    }
}