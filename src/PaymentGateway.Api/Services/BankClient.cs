using PaymentGateway.Api.Models.Bank;

namespace PaymentGateway.Api.Services;

public class BankClient : IBankClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<BankClient> _logger;

    public BankClient(HttpClient httpClient, ILogger<BankClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<BankClientResult> SendAsync(BankPaymentRequest request, CancellationToken cancellationToken = default)
    {
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CardLastFour"] = request.CardNumber[^4..],
            ["Amount"] = request.Amount,
            ["Currency"] = request.Currency
        }))
        {
            _logger.LogInformation("Sending payment request to bank");

            try
            {
                var response = await _httpClient.PostAsJsonAsync("/payments", request, cancellationToken);

                _logger.LogInformation("Bank responded with status {StatusCode}", (int)response.StatusCode);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Bank returned non-success status {StatusCode}", (int)response.StatusCode);
                    return new BankClientResult.Unavailable();
                }

                var bankResponse = await response.Content.ReadFromJsonAsync<BankPaymentResponse>(cancellationToken);
                return new BankClientResult.Success(bankResponse!);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Propagate — the caller (or ASP.NET Core) handles cancellation, not us.
                throw;
            }
            catch (TaskCanceledException ex)
            {
                _logger.LogError(ex, "Request to bank timed out");
                return new BankClientResult.TimedOut();
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "HTTP error communicating with bank. StatusCode: {StatusCode}", ex.StatusCode);
                return new BankClientResult.Unavailable();
            }
        }
    }
}
