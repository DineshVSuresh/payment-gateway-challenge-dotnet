namespace PaymentGateway.Api.Models.Api;

/// <summary>
/// Represents the outcome of a get payment request from the handler's perspective.
/// </summary>
public abstract record GetPaymentResult
{
    /// <summary>Payment was found in the repository.</summary>
    public sealed record Found(PaymentResponse Payment) : GetPaymentResult;

    /// <summary>No payment exists with the given ID.</summary>
    public sealed record NotFound : GetPaymentResult;
}
