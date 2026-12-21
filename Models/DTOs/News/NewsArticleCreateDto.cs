
using System.ComponentModel.DataAnnotations;
using ThuVienDienTuApi.Models.News;

namespace ThuVienDienTuApi.Models.DTOs.News
{
    public class NewsArticleCreateDto
    {
        [Required(ErrorMessage = "Vui lòng nhập tiêu đề tin tức.")]
        [StringLength(300, ErrorMessage = "Tiêu đề không được vượt quá 300 ký tự.")]
        public string Title { get; set; } = string.Empty;

        [StringLength(350, ErrorMessage = "Slug không được vượt quá 350 ký tự.")]
        public string? Slug { get; set; }

        [StringLength(1000, ErrorMessage = "Tóm tắt không được vượt quá 1000 ký tự.")]
        public string? Summary { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập nội dung tin tức.")]
        public string Content { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Đường dẫn ảnh không được vượt quá 1000 ký tự.")]
        public string? ThumbnailUrl { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn danh mục tin tức.")]
        [StringLength(36, ErrorMessage = "Mã danh mục không hợp lệ.")]
        public string CategoryId { get; set; } = string.Empty;

        public bool IsFeatured { get; set; } = false;

        [EnumDataType(typeof(NewsArticleStatus),
            ErrorMessage = "Trạng thái tin tức không hợp lệ.")]
        public NewsArticleStatus Status { get; set; } = NewsArticleStatus.Draft;

        [StringLength(300, ErrorMessage = "Meta title không được vượt quá 300 ký tự.")]
        public string? MetaTitle { get; set; }

        [StringLength(500, ErrorMessage = "Meta description không được vượt quá 500 ký tự.")]
        public string? MetaDescription { get; set; }
    }
}
