using ThuVienDienTuApi.Models.Enums;

namespace ThuVienDienTuApi.Models.Payments;

public class TopupOrder
{
    public Guid Id { get; set; }

    /*
    =====================================
    ORDER
    =====================================
    */

    public string OrderCode { get; set; }
        = string.Empty;

    public string UserId { get; set; }
        = string.Empty;

    /*
    =====================================
    MONEY
    =====================================
    */

    public int Amount { get; set; }

    public int CoinAmount { get; set; }

    public int BonusCoin { get; set; }

    /*
    =====================================
    PAYMENT STATUS
    =====================================
    */

    public string Status { get; set; }
        = PaymentStatus.Pending;

    /*
    =====================================
    PAYMENT PROVIDER
    =====================================
    */

    /*
    Ví dụ:
    SePay
    VNPay
    PayOS
    */
    public string? ProviderName { get; set; }

    /*
    Kênh thanh toán
    Ví dụ:
    bank_transfer
    sepay
    vnpay
    */
    public string? Gateway { get; set; }

    /*
    Mã giao dịch bên đối tác
    */
    public string? ProviderTransactionId { get; set; }

    /*
    Mã tham chiếu đối tác
    */
    public string? ProviderReference { get; set; }

    /*
    JSON trả về từ đối tác
    */
    public string? ProviderResponse { get; set; }

    /*
    =====================================
    BANK
    =====================================
    */

    public string? BankCode { get; set; }

    public string? BankTransactionId { get; set; }

    /*
    =====================================
    QR
    =====================================
    */

    public string? QrContent { get; set; }

    public string? QrImageUrl { get; set; }

    /*
    =====================================
    NOTE
    =====================================
    */

    public string? Note { get; set; }

    /*
    =====================================
    TIME
    =====================================
    */

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    /*
    Mặc định hết hạn sau 15 phút
    */
    public DateTime ExpiredAt { get; set; }
        = DateTime.UtcNow.AddMinutes(15);

    public DateTime? PaidAt { get; set; }

    public DateTime? CreditedAt { get; set; }

    /*
    =====================================
    HELPER
    =====================================
    */

    public bool IsExpired =>
        DateTime.UtcNow >= ExpiredAt;

    /*
    =====================================
    NAVIGATION
    =====================================
    */

    public User? User { get; set; }
}