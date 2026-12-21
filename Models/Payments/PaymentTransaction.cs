namespace ThuVienDienTuApi.Models.Payments;

public class PaymentTransaction
{
    public Guid Id { get; set; }

    /*
    =====================================
    BANK
    =====================================
    */

    public string BankTransactionId { get; set; }
        = string.Empty;

    public string? BankCode { get; set; }

    /*
    =====================================
    PROVIDER
    =====================================
    */

    /*
    Ví dụ:
    SePay
    VNPay
    PayOS
    */
    public string ProviderName { get; set; }
        = "SePay";

    /*
    JSON response từ đối tác
    */
    public string ProviderResponse { get; set; }
        = string.Empty;

    /*
    =====================================
    ORDER
    =====================================
    */

    public string OrderCode { get; set; }
        = string.Empty;

    /*
    =====================================
    MONEY
    =====================================
    */

    public int Amount { get; set; }

    /*
    =====================================
    STATUS
    =====================================
    */

    public string Status { get; set; }
        = "Pending";

    public bool IsProcessed { get; set; }

    /*
    =====================================
    TIME
    =====================================
    */

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? ProcessedAt { get; set; }
}