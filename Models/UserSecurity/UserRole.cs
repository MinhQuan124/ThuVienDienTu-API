using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Models.UserSecurity
{
    /// <summary>
    /// Quan hệ giữa User và Role.
    ///
    /// Một User có thể được gán nhiều Role.
    /// Một Role có thể được gán cho nhiều User.
    /// </summary>
    public class UserRole
    {
        /// <summary>
        /// ID tài khoản người dùng.
        /// </summary>
        public string UserId { get; set; } = string.Empty;

        /// <summary>
        /// Navigation đến User.
        /// </summary>
        public User User { get; set; } = null!;

        /// <summary>
        /// ID Role.
        /// </summary>
        public string RoleId { get; set; } = string.Empty;

        /// <summary>
        /// Navigation đến Role.
        /// </summary>
        public Role Role { get; set; } = null!;

        /// <summary>
        /// Thời điểm gán Role.
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Người thực hiện việc gán Role.
        /// </summary>
        public string? CreatedBy { get; set; }
    }
}