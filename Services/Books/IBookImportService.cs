using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Services.Books
{
    public interface IBookImportService
    {
        Task<List<Page>> ImportPdfAsync(
            string bookId,
            IFormFile file);

        Task<List<Page>> ImportWordAsync(
            string bookId,
            IFormFile file);
    }
}