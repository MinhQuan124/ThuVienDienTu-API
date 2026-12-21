namespace ThuVienDienTuApi.Models.Payments;

public class PaymentStatusResult
{
    public bool Success { get; set; }

    public bool IsPaid { get; set; }

    public string? ProviderTransactionId { get; set; }

    public string? BankTransactionId { get; set; }

    public string? Message { get; set; }

    public DateTime? PaidAt { get; set; }
}