using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Handlers;

public class PaymentsHandler : IPaymentsHandler
{
    private readonly IBankClient _bankClient;
    private readonly IPaymentsRepository _paymentsRepository;
    private readonly ILogger<PaymentsHandler> _logger;

    public PaymentsHandler(IBankClient bankClient, IPaymentsRepository paymentsRepository, ILogger<PaymentsHandler> logger)
    {
        _bankClient = bankClient;
        _paymentsRepository = paymentsRepository;
        _logger = logger;
    }

    public Task<PostPaymentResponse?> GetPaymentAsync(Guid id)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["PaymentId"] = id }))
        {
            _logger.LogInformation("Retrieving payment");

            var payment = _paymentsRepository.Get(id);

            if (payment is null)
                _logger.LogWarning("Payment not found");
            else
                _logger.LogInformation("Payment retrieved successfully");

            return Task.FromResult(payment);
        }
    }

    public async Task<PostPaymentResponse?> CreatePaymentAsync(PaymentRequest request)
    {
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CardLastFour"] = request.CardNumber[^4..],
            ["Currency"] = request.Currency,
            ["Amount"] = request.Amount
        }))
        {
            _logger.LogInformation("Processing payment");

            var bankRequest = new BankPaymentRequest
            {
                CardNumber = request.CardNumber,
                ExpiryDate = $"{request.ExpiryMonth:D2}/{request.ExpiryYear}",
                Currency = request.Currency,
                Amount = request.Amount,
                Cvv = request.Cvv
            };

            var bankResponse = await _bankClient.SendAsync(bankRequest);

            if (bankResponse is null)
            {
                _logger.LogError("Payment processing failed — bank unavailable");
                return null;
            }

            var status = bankResponse.Authorized ? PaymentStatus.Authorized : PaymentStatus.Declined;

            var payment = new PostPaymentResponse
            {
                Id = Guid.NewGuid(),
                Status = status,
                CardNumberLastFour = int.Parse(request.CardNumber[^4..]),
                ExpiryMonth = request.ExpiryMonth,
                ExpiryYear = request.ExpiryYear,
                Currency = request.Currency,
                Amount = request.Amount
            };

            _paymentsRepository.Add(payment);
            _logger.LogInformation("Payment {PaymentId} stored successfully with status {Status}", payment.Id, payment.Status);

            return payment;
        }
    }
}
