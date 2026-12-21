
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace ThuVienDienTuApi.Authorization
{
    /// <summary>
    /// Tạo policy phân quyền động.
    /// Hỗ trợ cả:
    /// Permission:Books.View
    /// Books.View (tương thích mã cũ)
    /// </summary>
    public sealed class PermissionPolicyProvider
        : DefaultAuthorizationPolicyProvider
    {
        public const string Prefix = "Permission:";

        public PermissionPolicyProvider(
            IOptions<AuthorizationOptions> options)
            : base(options)
        {
        }

        public override async Task<AuthorizationPolicy?> GetPolicyAsync(
            string policyName)
        {
            if (string.IsNullOrWhiteSpace(policyName))
                return null;

            string permissionCode;

            if (policyName.StartsWith(
                Prefix,
                StringComparison.OrdinalIgnoreCase))
            {
                permissionCode =
                    policyName[Prefix.Length..].Trim();
            }
            else
            {
                // Ưu tiên policy thông thường đã đăng ký.
                var existingPolicy =
                    await base.GetPolicyAsync(policyName);

                if (existingPolicy != null)
                    return existingPolicy;

                // Tương thích policy quyền cũ.
                if (!policyName.Contains('.'))
                    return null;

                permissionCode = policyName.Trim();
            }

            if (string.IsNullOrWhiteSpace(permissionCode))
                return null;

            return new AuthorizationPolicyBuilder(
                    CookieAuthenticationDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .RequireRole("Admin", "Staff")
                .AddRequirements(
                    new PermissionRequirement(permissionCode))
                .Build();
        }
    }
}
