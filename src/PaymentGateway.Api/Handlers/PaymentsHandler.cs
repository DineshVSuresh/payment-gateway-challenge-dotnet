using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Handlers;

public class PaymentsHandler : IPaymentsHandler
{
    private readonly IBankClient _bankClient;
    private readonly PaymentsRepository _paymentsRepository;

    public PaymentsHandler(IBankClient bankClient, PaymentsRepository paymentsRepository)
    {
        _bankClient = bankClient;
        _paymentsRepository = paymentsRepository;
    }

    public async Task<PostPaymentResponse?> CreatePaymentAsync(PostPaymentRequest request)
    {
        var bankRequest = new BankPaymentRequest
        {
            CardNumber = request.CardNumberLastFour.ToString(),
            ExpiryDate = $"{request.ExpiryMonth:D2}/{request.ExpiryYear}",
            Currency = request.Currency,
            Amount = request.Amount,
            Cvv = request.Cvv.ToString()
        };

        var bankResponse = await _bankClient.SendAsync(bankRequest);

        var status = bankResponse switch
        {
            { Authorized: true } => PaymentStatus.Authorized,
            { Authorized: false } => PaymentStatus.Declined,
            null => PaymentStatus.Rejected
        };

        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = status,
            CardNumberLastFour = request.CardNumberLastFour % 10000,
            ExpiryMonth = request.ExpiryMonth,
            ExpiryYear = request.ExpiryYear,
            Currency = request.Currency,
            Amount = request.Amount
        };

        _paymentsRepository.Add(payment);

        return payment;
    }
}
