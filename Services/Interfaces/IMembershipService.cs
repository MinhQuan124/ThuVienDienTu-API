using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Models.Membership;

namespace ThuVienDienTuApi.Services.Interfaces
{
    public interface IMembershipService
    {
        Task<MembershipPlan?> GetActivePlan(string userId);

        Task<int> GetMaxFriends(string userId);

        Task<bool> CanAddFriend(string userId);

        Task<int> GetMaxConcurrentReading(string userId);

        Task<bool> CanReadMoreBooks(string userId);

        Task<bool> CanReadVipBook(string userId);

        Task<int> GetMaxTopicsPerWeek(string userId);

        Task<bool> CanCreateTopic(string userId);

        Task<bool> CanUseGroupChat(string userId);

        Task<int> GetMonthlyCoinAmount(string userId);

        Task<MembershipInfo> GetMembershipInfo(string userId);

        // ================= BORROW =================

        Task<int> GetMaxBorrowDays(string userId);

        Task<int> GetMaxPhysicalBooks(string userId);

        Task<int> GetMaxReservations(string userId);

        Task<bool> CanBorrowPhysicalBook(string userId);

        Task<int> GetRemainingReadingSlots(string userId);

        Task<int> GetRemainingPhysicalSlots(string userId);

        Task<int> GetRemainingReservations(string userId);

        void ClearMembershipCache(string userId);
    }
}