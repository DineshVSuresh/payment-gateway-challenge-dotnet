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

    public async Task<GetPaymentResult> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["PaymentId"] = id }))
        {
            _logger.LogInformation("Retrieving payment");

            var payment = await _paymentsRepository.GetAsync(id, cancellationToken);

            if (payment is null)
            {
                _logger.LogWarning("Payment not found");
                return new GetPaymentResult.NotFound();
            }

            _logger.LogInformation("Payment retrieved successfully");
            return new GetPaymentResult.Found(ToResponse(payment));
        }
    }

    public async Task<CreatePaymentResult> CreatePaymentAsync(PaymentRequest request, CancellationToken cancellationToken = default)
    {
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CardLastFour"] = request.CardNumber[^4..],
            ["Currency"] = request.Currency,
            ["Amount"] = request.Amount
        }))
        {
            _logger.LogInformation("Processing payment");

            // Basic idempotency check: if a payment with the same card, amount and payment date already exists, return it instead of creating a new one.
            var existing = await _paymentsRepository.FindDuplicateAsync(
                request.CardNumber, request.Amount, request.PaymentDate, cancellationToken);

            if (existing is not null)
            {
                _logger.LogInformation("Duplicate payment detected, returning existing payment {PaymentId}", existing.Id);
                return new CreatePaymentResult.Success(ToResponse(existing));
            }

            var bankRequest = new BankPaymentRequest
            {
                CardNumber = request.CardNumber,
                ExpiryDate = $"{request.ExpiryMonth:D2}/{request.ExpiryYear}",
                Currency = request.Currency,
                Amount = request.Amount,
                Cvv = request.Cvv
            };

            var bankResult = await _bankClient.SendAsync(bankRequest, cancellationToken);

            switch (bankResult)
            {
                case BankClientResult.TimedOut:
                    _logger.LogError("Payment processing failed — bank timed out");
                    return new CreatePaymentResult.BankTimedOut();

                case BankClientResult.Unavailable:
                    _logger.LogError("Payment processing failed — bank unavailable");
                    return new CreatePaymentResult.BankUnavailable();

                case BankClientResult.Success success:
                    var payment = new Payment
                    {
                        Id = Guid.NewGuid(),
                        Status = success.Response.Authorized ? PaymentStatus.Authorized : PaymentStatus.Declined,
                        CardNumber = request.CardNumber,
                        ExpiryMonth = request.ExpiryMonth,
                        ExpiryYear = request.ExpiryYear,
                        Currency = request.Currency,
                        Amount = request.Amount,
                        PaymentDate = request.PaymentDate,
                        CreatedAt = DateTimeOffset.UtcNow
                    };

                    _paymentsRepository.Add(payment);
                    _logger.LogInformation("Payment {PaymentId} stored with status {Status}", payment.Id, payment.Status);

                    //// Before returning, redact the card number to only include the last four digits, for security reasons. We can still return the last four digits in the response.
                    //payment.CardNumber = request.CardNumber[^4..];

                    return new CreatePaymentResult.Success(ToResponse(payment));

                default:
                    throw new InvalidOperationException($"Unhandled bank result type: {bankResult.GetType().Name}");
            }
        }
    }

    private static PaymentResponse ToResponse(Payment payment) => new()
    {
        Id = payment.Id,
        Status = payment.Status,
        CardNumberLastFour = payment.CardNumber[^4..],
        ExpiryMonth = payment.ExpiryMonth,
        ExpiryYear = payment.ExpiryYear,
        Currency = payment.Currency,
        Amount = payment.Amount,
        PaymentDate = payment.PaymentDate,
        CreatedAt = payment.CreatedAt
    };
}
