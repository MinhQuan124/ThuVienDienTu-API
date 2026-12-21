using ThuVienDienTuApi.Models.Payments;

namespace ThuVienDienTuApi.Services.PaymentProviders.Interfaces;

public interface IPaymentProvider
{
    Task<CreatePaymentResult>
        CreatePaymentAsync(
            TopupOrder order);

    Task<PaymentStatusResult>
        GetPaymentStatusAsync(
            string orderCode);
}