namespace PaymentGateway.Api.Models.Entities;

public class Payment
{
    public Guid Id { get; set; }
    public PaymentStatus Status { get; set; }
    public string CardNumberLastFour { get; set; } = string.Empty;
    public int ExpiryMonth { get; set; }
    public int ExpiryYear { get; set; }
    public string Currency { get; set; } = string.Empty;
    /// <summary>
    /// The payment amount in minor currency units (e.g. 1050 = $10.50, 1 = $0.01).
    /// </summary>
    public int Amount { get; set; }
}
