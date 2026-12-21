
namespace ThuVienDienTuApi.Models.Enums
{
    /// <summary>
    /// =========================================
    /// TRANSACTION TYPES
    /// =========================================
    /// Quy ước:
    /// - snake_case
    /// - không đổi value sau khi production
    /// - dùng cho:
    ///     + wallet history
    ///     + admin report
    ///     + analytics
    ///     + audit log
    /// =========================================
    /// </summary>
    public static class TransactionTypes
    {
        /*
        =========================================
        BORROW
        =========================================
        */

        /// <summary>
        /// Mượn sách
        /// </summary>
        public const string BorrowBook =
            "borrow_book";

        /*
        =========================================
        RENTAL
        =========================================
        */

        /// <summary>
        /// Thuê sách bằng xu
        /// </summary>
        public const string RentBook =
            "rent_book";

        /// <summary>
        /// Gia hạn thuê sách
        /// </summary>
        public const string ExtendRental =
            "extend_rental";

        /*
        =========================================
        MEMBERSHIP
        =========================================
        */

        /// <summary>
        /// Mua membership mới
        /// </summary>
        public const string MembershipPurchase =
            "membership_purchase";

     
public const string MembershipSchedule = "membership_schedule";



        /// <summary>
        /// Nâng cấp membership
        /// </summary>
        public const string MembershipUpgrade =
            "membership_upgrade";

        /*
        =========================================
        WALLET
        =========================================
        */

        /// <summary>
        /// Thưởng khi đăng ký
        /// </summary>
        public const string RegisterBonus =
            "register_bonus";

        /// <summary>
        /// Nạp xu
        /// </summary>
        public const string Topup =
            "topup";

        /// <summary>
        /// Hoàn xu
        /// </summary>
        public const string Refund =
            "refund";

        /// <summary>
        /// Admin cộng/trừ xu thủ công
        /// </summary>
        public const string AdminAdjust =
            "admin_adjust";

        /*
        =========================================
        PENALTY
        =========================================
        */

        /// <summary>
        /// Phạt trả sách trễ
        /// </summary>
        public const string LateFee =
            "late_fee";
    }
}
