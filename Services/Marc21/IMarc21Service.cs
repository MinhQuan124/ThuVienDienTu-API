using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Services.Books.Marc21
{
    /// <summary>
    /// Dịch vụ quản lý biểu ghi MARC21.
    /// </summary>
    public interface IMarc21Service
    {
        /// <summary>
        /// Tái tạo toàn bộ biểu ghi MARC21 của tài liệu.
        /// Nếu tài liệu đã có MARC21 thì sẽ xóa và sinh lại từ dữ liệu hiện tại.
        /// </summary>
        /// <param name="bookId">Mã tài liệu.</param>
        Task RegenerateAsync(string bookId);
    }
}