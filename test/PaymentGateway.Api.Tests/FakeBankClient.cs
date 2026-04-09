using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Services;

public class FakeBankClient : IBankClient
{
    private readonly BankClientResult _result;

    public FakeBankClient(BankClientResult result)
    {
        _result = result;
    }

    public Task<BankClientResult> SendAsync(BankPaymentRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult(_result);
}