
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using ThuVienDienTuApi.Models.News;

namespace ThuVienDienTuApi.Models.ViewModels.News
{
    public class NewsArticleFormViewModel
    {
        public string? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề tin tức.")]
        [StringLength(300, ErrorMessage = "Tiêu đề không được vượt quá 300 ký tự.")]
        public string Title { get; set; } = string.Empty;

        [StringLength(350, ErrorMessage = "Slug không được vượt quá 350 ký tự.")]
        public string? Slug { get; set; }

        [StringLength(1000, ErrorMessage = "Tóm tắt không được vượt quá 1000 ký tự.")]
        public string? Summary { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập nội dung tin tức.")]
        public string Content { get; set; } = string.Empty;

        // Tệp mới được gửi từ trình duyệt.
        // Controller phải kiểm tra và lưu tệp; không lưu IFormFile vào DB.
        public IFormFile? ThumbnailFile { get; set; }

        // Đường dẫn ảnh hiện tại để hiển thị ở trang sửa.
        // Không được tin cậy giá trị này từ form khi lưu.
        [StringLength(1000)]
        public string? ThumbnailUrl { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn chuyên mục.")]
        [StringLength(36)]
        public string CategoryId { get; set; } = string.Empty;

        public NewsArticleStatus Status { get; set; } = NewsArticleStatus.Draft;

        public bool IsFeatured { get; set; }

        [StringLength(300, ErrorMessage = "Tiêu đề SEO không được vượt quá 300 ký tự.")]
        public string? MetaTitle { get; set; }

        [StringLength(500, ErrorMessage = "Mô tả SEO không được vượt quá 500 ký tự.")]
        public string? MetaDescription { get; set; }
    }
}
