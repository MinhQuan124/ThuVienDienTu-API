using ThuVienDienTuApi.Models.Payments;

namespace ThuVienDienTuApi.Services.Interfaces;

public interface ISePayProvider
{
    Task<bool> TestConnectionAsync(
        PaymentSettings settings,
        CancellationToken cancellationToken = default);

    Task<List<SePayTransaction>>
        GetTransactionsAsync(
            PaymentSettings settings,
            CancellationToken cancellationToken = default);

    Task<string?> FindBankTransactionIdByOrderCodeAsync(
        PaymentSettings settings,
        string orderCode,
        CancellationToken cancellationToken = default);
}