
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.ViewModels.News
{
    public class NewsCategoryFormViewModel
    {
        public string? Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên danh mục.")]
        [StringLength(255, ErrorMessage = "Tên danh mục không được vượt quá 255 ký tự.")]
        public string Name { get; set; } = string.Empty;

        [StringLength(300, ErrorMessage = "Đường dẫn không được vượt quá 300 ký tự.")]
        public string Slug { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "Mô tả không được vượt quá 1.000 ký tự.")]
        public string? Description { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Thứ tự phải lớn hơn hoặc bằng 0.")]
        public int SortOrder { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
