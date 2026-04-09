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

    public Task<GetPaymentResult> GetPaymentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using (_logger.BeginScope(new Dictionary<string, object> { ["PaymentId"] = id }))
        {
            _logger.LogInformation("Retrieving payment");

            var payment = _paymentsRepository.Get(id);

            if (payment is null)
            {
                _logger.LogWarning("Payment not found");
                return Task.FromResult<GetPaymentResult>(new GetPaymentResult.NotFound());
            }

            _logger.LogInformation("Payment retrieved successfully");
            return Task.FromResult<GetPaymentResult>(new GetPaymentResult.Found(ToResponse(payment)));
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
                        CardNumberLastFour = request.CardNumber[^4..],
                        ExpiryMonth = request.ExpiryMonth,
                        ExpiryYear = request.ExpiryYear,
                        Currency = request.Currency,
                        Amount = request.Amount
                    };

                    _paymentsRepository.Add(payment);
                    _logger.LogInformation("Payment {PaymentId} stored with status {Status}", payment.Id, payment.Status);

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
        CardNumberLastFour = payment.CardNumberLastFour,
        ExpiryMonth = payment.ExpiryMonth,
        ExpiryYear = payment.ExpiryYear,
        Currency = payment.Currency,
        Amount = payment.Amount
    };
}
