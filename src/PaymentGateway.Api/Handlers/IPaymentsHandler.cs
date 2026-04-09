using PaymentGateway.Api.Models.Api;

namespace PaymentGateway.Api.Handlers;

public interface IPaymentsHandler
{
    Task<PaymentResponse?> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default);
    Task<PaymentResponse?> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default);
}
