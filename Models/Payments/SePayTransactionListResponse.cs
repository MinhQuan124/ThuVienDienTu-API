using System.Text.Json.Serialization;

namespace ThuVienDienTuApi.Models.Payments;

public class SePayTransactionListResponse
{
    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("transactions")]
    public List<SePayTransaction> Transactions { get; set; }
        = new();
}