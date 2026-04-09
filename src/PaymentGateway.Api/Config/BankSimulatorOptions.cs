namespace PaymentGateway.Api.Config;

public class BankSimulatorOptions
{
    public const string SectionName = "BankSimulator";

    public string BaseUrl { get; set; } = string.Empty;
    public RetryOptions Retry { get; set; } = new();

    public class RetryOptions
    {
        public int MaxAttempts { get; set; }
        public int DelayMilliseconds { get; set; }
        public int TimeoutSeconds { get; set; }
    }
}
