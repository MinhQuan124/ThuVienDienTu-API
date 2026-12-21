using System.Security.Claims;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Infrastructure.Middleware
{
    public class MembershipMiddleware
    {
        private readonly RequestDelegate _next;

        public MembershipMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task Invoke(
            HttpContext context,
            IMembershipService membershipService)
        {
            var userId =
                context.User.FindFirstValue(
                    ClaimTypes.NameIdentifier);

            if (!string.IsNullOrEmpty(userId))
            {
                var membership =
                    await membershipService
                    .GetMembershipInfo(userId);

                context.Items["Membership"] = membership;
            }

            await _next(context);
        }
    }
}