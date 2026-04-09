namespace PaymentGateway.Api.Models.Api;

/// <summary>
/// Represents the outcome of a create payment request from the handler's perspective.
/// </summary>
public abstract record CreatePaymentResult
{
    /// <summary>Payment was processed (authorized or declined) by the bank.</summary>
    public sealed record Success(PaymentResponse Payment) : CreatePaymentResult;

    /// <summary>Bank could not be reached or returned a non-success status.</summary>
    public sealed record BankUnavailable : CreatePaymentResult;

    /// <summary>Bank did not respond within the configured timeout.</summary>
    public sealed record BankTimedOut : CreatePaymentResult;
}
