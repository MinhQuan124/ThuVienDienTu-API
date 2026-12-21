namespace ThuVienDienTuApi.Models.UserSecurity
{
    /// <summary>
    /// Quan hệ Role - Permission.
    ///
    /// Một Role có nhiều Permission.
    /// Một Permission có thể thuộc nhiều Role.
    /// </summary>
    public class RolePermission
    {
        public string RoleId { get; set; } = string.Empty;

        public Role Role { get; set; } = null!;

        public string PermissionId { get; set; } = string.Empty;

        public Permission Permission { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}