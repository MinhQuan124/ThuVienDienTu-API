using ThuVienDienTuApi.Models.DTOs.Borrow;

namespace ThuVienDienTuApi.Services.Interfaces
{
    public interface IBookService
    {
        Task<BookStatusDto> GetBookStatus(
            string userId,
            string bookId);
    }
}