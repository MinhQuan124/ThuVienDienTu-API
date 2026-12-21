
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    /// <summary>
    /// Lưu cấu hình giao diện website theo từng nhóm.
    /// Ví dụ: Homepage, Footer, Theme.
    /// </summary>
    public sealed class SiteConfiguration
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Key { get; set; } = string.Empty;

        [Required]
        public string ValueJson { get; set; } = "{}";

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }
    }
}
