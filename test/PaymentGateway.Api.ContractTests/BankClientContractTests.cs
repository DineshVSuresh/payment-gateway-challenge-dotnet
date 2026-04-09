using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Services;

using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace PaymentGateway.Api.ContractTests;

public class BankClientContractTests : IDisposable
{
    private readonly WireMockServer _server;
    private readonly BankClient _bankClient;

    private static readonly BankPaymentRequest ValidRequest = new()
    {
        CardNumber = "2222405343248877",
        ExpiryDate = "04/2025",
        Currency = "GBP",
        Amount = 100,
        Cvv = "123"
    };

    public BankClientContractTests()
    {
        _server = WireMockServer.Start();

        var httpClient = new HttpClient { BaseAddress = new Uri(_server.Url!) };
        _bankClient = new BankClient(httpClient, NullLogger<BankClient>.Instance);
    }

    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
    }

    // ── Request contract ─────────────────────────────────────────────────────

    [Fact]
    public async Task SendAsync_PostsToCorrectEndpoint()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(AuthorizedResponseBody()));

        await _bankClient.SendAsync(ValidRequest);

        var entry = _server.LogEntries.Should().ContainSingle().Subject;
        entry.RequestMessage.Path.Should().Be("/payments");
        entry.RequestMessage.Method.Should().Be("POST");
    }

    [Fact]
    public async Task SendAsync_SendsRequestWithSnakeCaseProperties()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(AuthorizedResponseBody()));

        await _bankClient.SendAsync(ValidRequest);

        var entry = _server.LogEntries.Should().ContainSingle().Subject;
        var body = JsonDocument.Parse(entry.RequestMessage.Body!);
        var root = body.RootElement;

        root.GetProperty("card_number").GetString().Should().Be(ValidRequest.CardNumber);
        root.GetProperty("expiry_date").GetString().Should().Be(ValidRequest.ExpiryDate);
        root.GetProperty("currency").GetString().Should().Be(ValidRequest.Currency);
        root.GetProperty("amount").GetInt32().Should().Be(ValidRequest.Amount);
        root.GetProperty("cvv").GetString().Should().Be(ValidRequest.Cvv);
    }

    [Fact]
    public async Task SendAsync_RequestContentTypeIsJson()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(AuthorizedResponseBody()));

        await _bankClient.SendAsync(ValidRequest);

        var entry = _server.LogEntries.Should().ContainSingle().Subject;
        entry.RequestMessage.Headers!["Content-Type"]
            .Should().Contain(h => h.Contains("application/json"));
    }

    // ── Response contract — authorized ───────────────────────────────────────

    [Fact]
    public async Task SendAsync_WhenBankAuthorizes_ReturnsSuccessWithAuthorizedTrue()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"authorized": true, "authorization_code": "auth-abc-123"}"""));

        var result = await _bankClient.SendAsync(ValidRequest);

        var success = result.Should().BeOfType<BankClientResult.Success>().Subject;
        success.Response.Authorized.Should().BeTrue();
        success.Response.AuthorizationCode.Should().Be("auth-abc-123");
    }

    // ── Response contract — declined ─────────────────────────────────────────

    [Fact]
    public async Task SendAsync_WhenBankDeclines_ReturnsSuccessWithAuthorizedFalse()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""{"authorized": false, "authorization_code": ""}"""));

        var result = await _bankClient.SendAsync(ValidRequest);

        var success = result.Should().BeOfType<BankClientResult.Success>().Subject;
        success.Response.Authorized.Should().BeFalse();
        success.Response.AuthorizationCode.Should().BeEmpty();
    }

    // ── Response contract — error scenarios ──────────────────────────────────

    [Theory]
    [InlineData(400)]
    [InlineData(500)]
    [InlineData(503)]
    public async Task SendAsync_WhenBankReturnsNonSuccess_ReturnsUnavailable(int statusCode)
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(statusCode));

        var result = await _bankClient.SendAsync(ValidRequest);

        result.Should().BeOfType<BankClientResult.Unavailable>();
    }

    [Fact]
    public async Task SendAsync_WhenBankTimesOut_ReturnsTimedOut()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithDelay(TimeSpan.FromSeconds(10)));

        var httpClient = new HttpClient
        {
            BaseAddress = new Uri(_server.Url!),
            Timeout = TimeSpan.FromMilliseconds(100)
        };
        var bankClient = new BankClient(httpClient, NullLogger<BankClient>.Instance);

        var result = await bankClient.SendAsync(ValidRequest);

        result.Should().BeOfType<BankClientResult.TimedOut>();
    }

    // ── Response contract — no extra fields expected ─────────────────────────

    [Fact]
    public async Task SendAsync_RequestBodyContainsOnlyExpectedFields()
    {
        _server
            .Given(Request.Create().WithPath("/payments").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody(AuthorizedResponseBody()));

        await _bankClient.SendAsync(ValidRequest);

        var entry = _server.LogEntries.Should().ContainSingle().Subject;
        var body = JsonDocument.Parse(entry.RequestMessage.Body!);
        var properties = body.RootElement.EnumerateObject().Select(p => p.Name).ToList();

        properties.Should().BeEquivalentTo(
            ["card_number", "expiry_date", "currency", "amount", "cvv"]);
    }

    private static string AuthorizedResponseBody() =>
        """{"authorized": true, "authorization_code": "auth-123"}""";
}
