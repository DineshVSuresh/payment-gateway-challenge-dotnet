using PaymentGateway.Api.Models.Bank;

namespace PaymentGateway.Api.Services;

public interface IBankClient
{
    Task<BankPaymentResponse?> SendAsync(BankPaymentRequest request, CancellationToken cancellationToken = default);
}
