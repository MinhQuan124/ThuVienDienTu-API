using ThuVienDienTuApi.Models.Membership;

namespace ThuVienDienTuApi.Extensions
{
    public static class MembershipExtensions
    {
        public static MembershipInfo GetMembership(
            this HttpContext context)
        {
            return context.Items["Membership"]
                as MembershipInfo
                ?? MembershipInfo.Free();
        }
    }
}