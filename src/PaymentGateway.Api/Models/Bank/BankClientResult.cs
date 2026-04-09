namespace PaymentGateway.Api.Models.Bank;

/// <summary>
/// Represents the outcome of a bank payment request.
/// </summary>
public abstract record BankClientResult
{
    /// <summary>Bank responded successfully. Response body contains authorization outcome.</summary>
    public sealed record Success(BankPaymentResponse Response) : BankClientResult;

    /// <summary>Bank could not be reached — network error or non-success HTTP status.</summary>
    public sealed record Unavailable : BankClientResult;

    /// <summary>Request exceeded the configured timeout before the bank responded.</summary>
    public sealed record TimedOut : BankClientResult;
}
