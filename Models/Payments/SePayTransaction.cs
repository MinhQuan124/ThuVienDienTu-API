using System.Text.Json.Serialization;

namespace ThuVienDienTuApi.Models.Payments;

public class SePayTransaction
{
    [JsonPropertyName("id")]
    public string Id { get; set; }
        = string.Empty;

    [JsonPropertyName("transaction_content")]
    public string TransactionContent { get; set; }
        = string.Empty;

    [JsonPropertyName("amount_in")]
    public string AmountIn { get; set; }
        = string.Empty;

    [JsonPropertyName("reference_number")]
    public string? ReferenceNumber { get; set; }

    [JsonPropertyName("transaction_date")]
    public string? TransactionDate { get; set; }

    [JsonPropertyName("account_number")]
    public string? AccountNumber { get; set; }

    [JsonPropertyName("bank_brand_name")]
    public string? BankBrandName { get; set; }
}