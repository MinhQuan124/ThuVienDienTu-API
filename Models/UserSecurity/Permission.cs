using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.UserSecurity
{
    /// <summary>
    /// Quyền thao tác cụ thể trong hệ thống.
    ///
    /// Ví dụ:
    /// Books.View
    /// Books.Create
    /// Books.Edit
    /// Books.Delete
    /// </summary>
    public class Permission
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        /// <summary>
        /// Mã quyền duy nhất dùng trong code.
        /// </summary>
        [Required]
        [StringLength(100)]
        public string Code { get; set; } = string.Empty;

        /// <summary>
        /// Tên hiển thị.
        /// </summary>
        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Nhóm chức năng.
        /// Ví dụ: Books, Readers, Staff, Forum...
        /// </summary>
        [Required]
        [StringLength(50)]
        public string Group { get; set; } = string.Empty;

        /// <summary>
        /// Mô tả quyền.
        /// </summary>
        [StringLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<RolePermission> RolePermissions { get; set; }
            = new List<RolePermission>();
    }
}