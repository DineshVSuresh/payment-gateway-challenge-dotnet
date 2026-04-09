using System.Text.Json.Serialization;

namespace PaymentGateway.Api.Models.Api;

public class PaymentResponse
{
    public Guid Id { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PaymentStatus Status { get; set; }
    public string CardNumberLastFour { get; set; } = string.Empty;
    public int ExpiryMonth { get; set; }
    public int ExpiryYear { get; set; }
    public string Currency { get; set; }
    /// <summary>
    /// The payment amount in minor currency units (e.g. 1050 = $10.50, 1 = $0.01).
    /// </summary>
    public int Amount { get; set; }
    /// <summary>
    /// The date and time the payment was made by the cardholder.
    /// </summary>
    public DateTimeOffset PaymentDate { get; set; }
    /// <summary>
    /// The date and time the payment record was created in this system.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}
