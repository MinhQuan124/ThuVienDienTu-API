using ThuVienDienTuApi.Models.Enums;

namespace ThuVienDienTuApi.Models.Payments;

public class PaymentQueue
{
    public Guid Id { get; set; }

    /*
    =====================================
    TRANSACTION
    =====================================
    */
    public Guid PaymentTransactionId { get; set; }

    public PaymentTransaction? PaymentTransaction { get; set; }

    /*
    =====================================
    ORDER
    =====================================
    */
    public string OrderCode { get; set; }
        = default!;

    /*
    =====================================
    STATUS
    =====================================
    */
    public string Status { get; set; }
        = PaymentQueueStatus.Ready;

    /*
    =====================================
    RETRY
    =====================================
    */
    public int RetryCount { get; set; }

    public string? LastError { get; set; }

    /*
    =====================================
    LOCK
    =====================================
    */
    public bool IsLocked { get; set; }

    public DateTime? LockedAt { get; set; }

    /*
    =====================================
    TIME
    =====================================
    */
    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? ProcessedAt { get; set; }
}