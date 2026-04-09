namespace PaymentGateway.Api.Models.Api;

public record PaymentRequest
{
    public string CardNumber { get; set; } = string.Empty;
    public int ExpiryMonth { get; set; }
    public int ExpiryYear { get; set; }
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// The payment amount in minor currency units (e.g. 1050 = $10.50, 1 = $0.01).
    /// </summary>
    public int Amount { get; set; }
    public string Cvv { get; set; } = string.Empty;
    /// <summary>
    /// The date and time the payment was made by the cardholder.
    /// </summary>
    public DateTimeOffset PaymentDate { get; set; }
}