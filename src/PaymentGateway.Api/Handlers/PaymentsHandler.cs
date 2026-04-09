using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Models.Entities;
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

    public Task<PaymentResponse?> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["PaymentId"] = id }))
        {
            _logger.LogInformation("Retrieving payment");

            var payment = _paymentsRepository.Get(id);

            if (payment is null)
            {
                _logger.LogWarning("Payment not found");
                return Task.FromResult<PaymentResponse?>(null);
            }

            _logger.LogInformation("Payment retrieved successfully");
            return Task.FromResult<PaymentResponse?>(ToResponse(payment));
        }
    }

    public async Task<PaymentResponse?> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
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

            var bankResponse = await _bankClient.SendAsync(bankRequest, cancellationToken);

            if (bankResponse is null)
            {
                _logger.LogError("Payment processing failed — bank unavailable");
                return null;
            }

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                Status = bankResponse.Authorized ? PaymentStatus.Authorized : PaymentStatus.Declined,
                CardNumberLastFour = request.CardNumber[^4..],
                ExpiryMonth = request.ExpiryMonth,
                ExpiryYear = request.ExpiryYear,
                Currency = request.Currency,
                Amount = request.Amount
            };

            _paymentsRepository.Add(payment);
            _logger.LogInformation("Payment {PaymentId} stored successfully with status {Status}", payment.Id, payment.Status);

            return ToResponse(payment);
        }
    }

    private static PaymentResponse ToResponse(Payment payment) => new()
    {
        Id = payment.Id,
        Status = payment.Status,
        CardNumberLastFour = payment.CardNumberLastFour,
        ExpiryMonth = payment.ExpiryMonth,
        ExpiryYear = payment.ExpiryYear,
        Currency = payment.Currency,
        Amount = payment.Amount
    };
}
