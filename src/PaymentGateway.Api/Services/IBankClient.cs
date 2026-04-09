using PaymentGateway.Api.Models.Bank;

namespace PaymentGateway.Api.Services;

public interface IBankClient
{
    Task<BankClientResult> SendAsync(BankPaymentRequest request, CancellationToken cancellationToken = default);
}
