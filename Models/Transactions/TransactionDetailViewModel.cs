namespace ThuVienDienTuApi.Models.Transactions;

public class TransactionDetailViewModel
{
    /*
    =========================================
    TRANSACTION
    =========================================
    */

    public string Id { get; set; } =
        string.Empty;

    public string Type { get; set; } =
        string.Empty;

    public string TypeLabel { get; set; } =
        string.Empty;

    public int Amount { get; set; }

    public int BalanceAfter { get; set; }

    public string Description { get; set; } =
        string.Empty;

    public DateTime CreatedAt { get; set; }

    /*
    =========================================
    USER
    =========================================
    */

    public string UserId { get; set; } =
        string.Empty;

    public string UserName { get; set; } =
        string.Empty;

    public string Email { get; set; } =
        string.Empty;

    /*
    =========================================
    REFERENCE
    =========================================
    */

    public string? ReferenceId { get; set; }

    public string? ReferenceType { get; set; }

    /*
    =========================================
    RENTAL INFO
    =========================================
    */

    public string? BookTitle { get; set; }

    public string? BookThumbnail { get; set; }

    public DateTime? RentalStartDate { get; set; }

    public DateTime? RentalExpireDate { get; set; }

    public bool? RentalIsActive { get; set; }

    public int? RentalCoinsPaid { get; set; }

    /*
    =========================================
    MEMBERSHIP INFO
    =========================================
    */

    public string? MembershipPlanName { get; set; }

    public DateTime? MembershipStartDate { get; set; }

    public DateTime? MembershipExpireDate { get; set; }

    public bool? MembershipIsActive { get; set; }

    /*
    =========================================
    UI HELPER
    =========================================
    */

    public bool HasRental =>
        !string.IsNullOrWhiteSpace(BookTitle);

    public bool HasMembership =>
        !string.IsNullOrWhiteSpace(MembershipPlanName);

    public string StatusLabel
    {
        get
        {
            /*
            =========================================
            RENTAL STATUS
            =========================================
            */
            if (RentalIsActive == true)
            {
                if (RentalExpireDate < DateTime.UtcNow)
                {
                    return "Quá hạn";
                }

                return "Đang thuê";
            }

            /*
            =========================================
            MEMBERSHIP STATUS
            =========================================
            */
            if (MembershipIsActive == true)
            {
                if (MembershipExpireDate < DateTime.UtcNow)
                {
                    return "Hết hạn";
                }

                return "Đang hoạt động";
            }

            return "-";
        }
    }
}
