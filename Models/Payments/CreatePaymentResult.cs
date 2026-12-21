namespace ThuVienDienTuApi.Models.Payments;

public class CreatePaymentResult
{
    public bool Success { get; set; }

    public string? OrderCode { get; set; }

    public string? PaymentUrl { get; set; }

    public string? QrContent { get; set; }

    public string? QrImageUrl { get; set; }

    public string? ProviderTransactionId { get; set; }

    public string? Message { get; set; }
}