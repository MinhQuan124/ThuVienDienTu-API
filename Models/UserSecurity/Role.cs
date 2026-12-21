using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.UserSecurity
{
    /// <summary>
    /// Vai trò của tài khoản trong hệ thống.
    ///
    /// Một Role có thể có nhiều Permission.
    /// Một User có thể được gán nhiều Role.
    /// </summary>
    public class Role
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// Mã Role dùng trong code.
        /// Ví dụ: Admin, Librarian, Cataloger...
        /// </summary>
        [Required]
        [StringLength(50)]
        public string Code { get; set; } = string.Empty;

        /// <summary>
        /// Tên hiển thị tiếng Việt.
        /// </summary>
        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Mô tả vai trò.
        /// </summary>
        [StringLength(500)]
        public string? Description { get; set; }

        /// <summary>
        /// Role hệ thống, không cho phép xóa tùy tiện.
        /// </summary>
        public bool IsSystem { get; set; } = false;

        /// <summary>
        /// Role đang được sử dụng.
        /// </summary>
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public ICollection<UserRole> UserRoles { get; set; }
            = new List<UserRole>();

        public ICollection<RolePermission> RolePermissions { get; set; }
            = new List<RolePermission>();
    }
}