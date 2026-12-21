
using System.ComponentModel.DataAnnotations;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Models.UserSecurity
{
    /// <summary>
    /// Mã khôi phục MFA của tài khoản Admin/Staff.
    ///
    /// Chỉ lưu hash, tuyệt đối không lưu mã khôi phục gốc.
    /// Mỗi mã chỉ được sử dụng một lần.
    /// </summary>
    public class UserMfaRecoveryCode
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// ID tài khoản sở hữu mã khôi phục.
        /// Đồng bộ kiểu dữ liệu với User.Id.
        /// </summary>
        [Required]
        [StringLength(450)]
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// SHA-256 hash dạng chuỗi hexadecimal (64 ký tự).
        /// Không lưu mã khôi phục gốc.
        /// </summary>
        [Required]
        [StringLength(64)]
        public string CodeHash { get; set; } = string.Empty;

        /// <summary>
        /// Thời điểm tạo mã, lưu UTC.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Thời điểm mã được sử dụng.
        /// Null nghĩa là mã chưa được sử dụng.
        /// </summary>
        public DateTime? UsedAt { get; set; }

        public User User { get; set; } = null!;
    }
}
