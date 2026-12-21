
using System.Collections.Generic;
using System.Threading.Tasks;
using ThuVienDienTuApi.Models.DTOs.News;

namespace ThuVienDienTuApi.Services.News
{
    /// <summary>
    /// Định nghĩa các nghiệp vụ quản lý tin tức và danh mục tin tức.
    /// </summary>
    public interface INewsService
    {
        // =========================================================
        // PUBLIC ARTICLES
        // =========================================================

        /// <summary>
        /// Lấy danh sách tin tức công khai có phân trang.
        /// Chỉ trả về tin đã xuất bản và đủ điều kiện hiển thị.
        /// </summary>
        Task<NewsPagedResultDto<NewsArticleDto>> GetPublicArticlesAsync(
            int page,
            int pageSize,
            string? categorySlug = null,
            string? keyword = null,
            bool? featured = null);

        /// <summary>
        /// Lấy chi tiết tin tức công khai theo slug.
        /// </summary>
        Task<NewsArticleDto?> GetPublicArticleBySlugAsync(
            string slug);

        // =========================================================
        // ADMIN ARTICLES
        // =========================================================

        /// <summary>
        /// Lấy danh sách tin tức trong trang quản trị có phân trang,
        /// hỗ trợ tìm kiếm, lọc danh mục và trạng thái.
        /// </summary>
        Task<NewsPagedResultDto<NewsArticleDto>> GetAdminArticlesAsync(
            int page,
            int pageSize,
            string? keyword = null,
            string? categoryId = null,
            string? status = null);

        /// <summary>
        /// Lấy chi tiết tin tức trong trang quản trị theo ID.
        /// </summary>
        Task<NewsArticleDto?> GetAdminArticleByIdAsync(
            string id);

        // =========================================================
        // CREATE / UPDATE / DELETE
        // =========================================================

        /// <summary>
        /// Tạo tin tức mới.
        /// actorUserId là ID tài khoản thực hiện thao tác.
        /// </summary>
        Task<NewsArticleDto> CreateAsync(
            NewsArticleCreateDto dto,
            string actorUserId);

        /// <summary>
        /// Cập nhật tin tức hiện có.
        /// Trả về null nếu không tìm thấy tin cần cập nhật.
        /// </summary>
        Task<NewsArticleDto?> UpdateAsync(
            string id,
            NewsArticleUpdateDto dto,
            string actorUserId);

        /// <summary>
        /// Xóa mềm tin tức theo ID.
        /// Trả về false nếu ID không hợp lệ hoặc không tìm thấy tin.
        /// </summary>
        Task<bool> SoftDeleteAsync(
            string id);

        // =========================================================
        // VIEW COUNT
        // =========================================================

        /// <summary>
        /// Tăng lượt xem cho tin tức công khai theo slug.
        /// Trả về false nếu tin không đủ điều kiện hiển thị.
        /// </summary>
        Task<bool> IncrementViewCountAsync(
            string slug);

        // =========================================================
        // CATEGORIES
        // =========================================================

        /// <summary>
        /// Lấy danh sách danh mục đang hoạt động và có tin công khai.
        /// </summary>
        Task<IReadOnlyList<NewsCategoryDto>> GetPublicCategoriesAsync();

        /// <summary>
        /// Lấy danh sách danh mục chưa bị xóa trong trang quản trị.
        /// </summary>
        Task<IReadOnlyList<NewsCategoryDto>> GetAdminCategoriesAsync();
    }
}