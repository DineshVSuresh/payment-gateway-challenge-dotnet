namespace PaymentGateway.Api.Models.Entities;

public class Payment
{
    public required Guid Id { get; set; }
    public required PaymentStatus Status { get; set; }
    public required string CardNumber { get; set; }
    public required int ExpiryMonth { get; set; }
    public required int ExpiryYear { get; set; }
    public required string Currency { get; set; }
    /// <summary>
    /// The payment amount in minor currency units (e.g. 1050 = $10.50, 1 = $0.01).
    /// </summary>
    public required int Amount { get; set; }
    /// <summary>
    /// The date and time the payment was made by the cardholder.
    /// </summary>
    public required DateTimeOffset PaymentDate { get; set; }
    /// <summary>
    /// The date and time the payment record was created in this system.
    /// </summary>
    public required DateTimeOffset CreatedAt { get; set; }
}
