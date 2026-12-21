using System.ComponentModel.DataAnnotations;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Models.UserSecurity
{
    /// <summary>
    /// Quyền được cấp trực tiếp cho từng tài khoản người dùng.
    ///
    /// RolePermission = quyền mặc định của Role.
    /// UserPermission = quyền thực tế được cấp riêng cho từng User.
    /// </summary>
    public class UserPermission
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        public User User { get; set; } = null!;

        [Required]
        public string PermissionId { get; set; } = string.Empty;

        public Permission Permission { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [StringLength(450)]
        public string? CreatedBy { get; set; }
    }
}