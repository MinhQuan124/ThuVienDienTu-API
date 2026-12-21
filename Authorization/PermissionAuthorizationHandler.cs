
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Authorization
{
    public sealed class PermissionAuthorizationHandler
        : AuthorizationHandler<PermissionRequirement>
    {
        private readonly AppDbContext _context;

        public PermissionAuthorizationHandler(AppDbContext context)
        {
            _context = context;
        }

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            PermissionRequirement requirement)
        {
            // 1. Phải đăng nhập.
            if (context.User.Identity?.IsAuthenticated != true)
                return;

            // 2. Lấy ID tài khoản từ Cookie/JWT.
            var userId = context.User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
                return;

            // 3. Kiểm tra tài khoản còn tồn tại và đang hoạt động.
            var user = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new
                {
                    u.Id,
                    u.Role,
                    u.IsActive
                })
                .FirstOrDefaultAsync();

            if (user == null || !user.IsActive)
                return;

            // 4. Theo quy ước hiện tại, Admin có toàn quyền.
            if (string.Equals(
                user.Role,
                "Admin",
                StringComparison.OrdinalIgnoreCase))
            {
                context.Succeed(requirement);
                return;
            }

            // 5. Chỉ tài khoản Staff được kiểm tra quyền chi tiết.
            if (!string.Equals(
                user.Role,
                "Staff",
                StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // 6. Kiểm tra quyền được cấp trực tiếp cho tài khoản.
            var hasDirectPermission = await _context.UserPermissions
                .AsNoTracking()
                .AnyAsync(up =>
                    up.UserId == userId &&
                    up.Permission.Code == requirement.PermissionCode &&
                    up.Permission.IsActive);

            if (hasDirectPermission)
            {
                context.Succeed(requirement);
                return;
            }

            // 7. Nếu không có quyền trực tiếp, kiểm tra quyền qua vai trò.
            var hasRolePermission = await _context.UserRoles
                .AsNoTracking()
                .AnyAsync(ur =>
                    ur.UserId == userId &&
                    ur.Role.IsActive &&
                    ur.Role.RolePermissions.Any(rp =>
                        rp.Permission.Code == requirement.PermissionCode &&
                        rp.Permission.IsActive));

            if (hasRolePermission)
            {
                context.Succeed(requirement);
            }
        }
    }
}
