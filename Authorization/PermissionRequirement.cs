using Microsoft.AspNetCore.Authorization;

namespace ThuVienDienTuApi.Authorization
{
    /// <summary>
    /// Đại diện cho yêu cầu kiểm tra một quyền cụ thể.
    /// Ví dụ: Books.View, Books.Create, News.Edit.
    /// </summary>
    public sealed class PermissionRequirement : IAuthorizationRequirement
    {
        public string PermissionCode { get; }

        public PermissionRequirement(string permissionCode)
        {
            if (string.IsNullOrWhiteSpace(permissionCode))
            {
                throw new ArgumentException(
                    "Mã quyền không được để trống.",
                    nameof(permissionCode));
            }

            PermissionCode = permissionCode.Trim();
        }
    }
}
