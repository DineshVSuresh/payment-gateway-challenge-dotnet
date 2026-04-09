using PaymentGateway.Api.Models.Api;

namespace PaymentGateway.Api.Handlers;

public interface IPaymentsHandler
{
    Task<CreatePaymentResult> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default);
    Task<GetPaymentResult> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default);
}
