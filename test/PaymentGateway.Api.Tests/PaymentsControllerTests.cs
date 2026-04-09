using System.Net;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Models.Entities;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests;



public class PaymentsControllerTests
{
    private const string TestApiKey = "super-secret-api-key-change-me";

    private static readonly PaymentRequest ValidRequest = new()
    {
        CardNumber = "22224053432488877",
        ExpiryMonth = 1,
        ExpiryYear = DateTime.UtcNow.Year + 1,
        Currency = "GBP",
        Amount = 100,
        Cvv = "123",
        PaymentDate = DateTimeOffset.UtcNow.AddMinutes(-5)
    };

    private static HttpClient BuildClient(IBankClient bankClient)
    {
        var client = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton(bankClient);
                }))
            .CreateClient();

        client.DefaultRequestHeaders.Add("X-Api-Key", TestApiKey);
        return client;
    }

    private static HttpClient BuildClientWithRepository(IPaymentsRepository repository)
    {
        var client = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton(repository);
                }))
            .CreateClient();

        client.DefaultRequestHeaders.Add("X-Api-Key", TestApiKey);
        return client;
    }

    // ── Authentication ──────────────────────────────────────────────────────────

    [Fact]
    public async Task CreatePayment_WhenNoApiKey_Returns401()
    {
        var client = new WebApplicationFactory<Program>().CreateClient();

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreatePayment_WhenInvalidApiKey_Returns401()
    {
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "wrong-key");

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetPayment_WhenNoApiKey_Returns401()
    {
        var client = new WebApplicationFactory<Program>().CreateClient();

        var response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── POST — happy path ─────────────────────────────────────────────────────

    [Fact]
    public async Task CreatePayment_WhenBankAuthorizes_ReturnsAuthorizedPayment()
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });
        var client = BuildClient(new FakeBankClient(bankResponse));

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PaymentResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Id.Should().NotBeEmpty();
        paymentResponse.Status.Should().Be(PaymentStatus.Authorized);
        paymentResponse.Currency.Should().Be(ValidRequest.Currency);
        paymentResponse.Amount.Should().Be(ValidRequest.Amount);
        paymentResponse.ExpiryMonth.Should().Be(ValidRequest.ExpiryMonth);
        paymentResponse.ExpiryYear.Should().Be(ValidRequest.ExpiryYear);
    }

    [Fact]
    public async Task CreatePayment_WhenBankDeclines_ReturnsDeclinedPaymentWithAllFields()
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = false, AuthorizationCode = string.Empty });
        var client = BuildClient(new FakeBankClient(bankResponse));

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PaymentResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Id.Should().NotBeEmpty();
        paymentResponse.Status.Should().Be(PaymentStatus.Declined);
        paymentResponse.CardNumberLastFour.Should().Be("8877");
        paymentResponse.Currency.Should().Be(ValidRequest.Currency);
        paymentResponse.Amount.Should().Be(ValidRequest.Amount);
        paymentResponse.ExpiryMonth.Should().Be(ValidRequest.ExpiryMonth);
        paymentResponse.ExpiryYear.Should().Be(ValidRequest.ExpiryYear);
    }

    [Fact]
    public async Task CreatePayment_ResponseContainsCorrectLastFourDigits()
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });
        var client = BuildClient(new FakeBankClient(bankResponse));

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PaymentResponse>();

        paymentResponse!.CardNumberLastFour.Should().Be("8877");
    }

    // ── POST — bank error responses ───────────────────────────────────────────

    [Fact]
    public async Task CreatePayment_WhenBankUnavailable_Returns502WithProblemDetails()
    {
        var client = BuildClient(new FakeBankClient(new BankClientResult.Unavailable()));

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(StatusCodes.Status502BadGateway);
        problem.Title.Should().Be("Bad Gateway");
    }

    [Fact]
    public async Task CreatePayment_WhenBankTimesOut_Returns504WithProblemDetails()
    {
        var client = BuildClient(new FakeBankClient(new BankClientResult.TimedOut()));

        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        response.StatusCode.Should().Be(HttpStatusCode.GatewayTimeout);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(StatusCodes.Status504GatewayTimeout);
        problem.Title.Should().Be("Gateway Timeout");
    }

    // ── POST then GET ─────────────────────────────────────────────────────────

    [Fact]
    public async Task CreatePayment_ThenRetrieve_ReturnsStoredPayment()
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });
        var client = BuildClient(new FakeBankClient(bankResponse));

        var createResponse = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var created = await createResponse.Content.ReadFromJsonAsync<PaymentResponse>();

        var getResponse = await client.GetAsync($"/api/Payments/{created!.Id}");
        var retrieved = await getResponse.Content.ReadFromJsonAsync<PaymentResponse>();

        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        retrieved.Should().NotBeNull();
        retrieved!.Id.Should().Be(created.Id);
        retrieved.Status.Should().Be(PaymentStatus.Authorized);
        retrieved.CardNumberLastFour.Should().Be(created.CardNumberLastFour);
        retrieved.Currency.Should().Be(created.Currency);
        retrieved.Amount.Should().Be(created.Amount);
        retrieved.ExpiryMonth.Should().Be(created.ExpiryMonth);
        retrieved.ExpiryYear.Should().Be(created.ExpiryYear);
    }

    // ── POST — card number validation ─────────────────────────────────────────

    [Theory]
    [InlineData("12345678901234")]         // 14 chars — minimum valid
    [InlineData("1234567890123456789")]    // 19 chars — maximum valid
    public async Task CreatePayment_WhenCardNumberIsAtBoundary_Returns200(string cardNumber)
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });
        var request = ValidRequest with { CardNumber = cardNumber };
        var response = await BuildClient(new FakeBankClient(bankResponse)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("1234567890123")]          // 13 chars — too short
    [InlineData("12345678901234567890")]   // 20 chars — too long
    [InlineData("2222405343248abc")]       // non-numeric characters
    [InlineData("")]                       // empty
    public async Task CreatePayment_WhenCardNumberIsInvalid_Returns422(string cardNumber)
    {
        var request = ValidRequest with { CardNumber = cardNumber };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── POST — expiry month validation ────────────────────────────────────────

    [Theory]
    [InlineData(0)]   // below range
    [InlineData(13)]  // above range
    public async Task CreatePayment_WhenExpiryMonthIsInvalid_Returns422(int month)
    {
        var request = ValidRequest with { ExpiryMonth = month };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── POST — expiry year validation ─────────────────────────────────────────

    [Fact]
    public async Task CreatePayment_WhenExpiryYearIsInPast_Returns422()
    {
        var request = ValidRequest with { ExpiryYear = DateTime.UtcNow.Year - 1 };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CreatePayment_WhenCardExpiredThisYear_Returns422()
    {
        if (DateTime.UtcNow.Month == 1) return; // no previous month in January

        var request = ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month - 1
        };

        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CreatePayment_WhenExpiryIsCurrentMonthAndYear_Returns422()
    {
        var request = ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month
        };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── POST — currency validation ────────────────────────────────────────────

    [Theory]
    [InlineData("JPY")]   // valid ISO code but not in allowed list
    [InlineData("US")]    // too short
    [InlineData("USDD")]  // too long
    [InlineData("usd")]   // lowercase
    [InlineData("")]      // empty
    public async Task CreatePayment_WhenCurrencyIsInvalid_Returns422(string currency)
    {
        var request = ValidRequest with { Currency = currency };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    public async Task CreatePayment_WhenCurrencyIsAllowed_Returns200(string currency)
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });
        var request = ValidRequest with { Currency = currency };
        var response = await BuildClient(new FakeBankClient(bankResponse)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ── POST — amount validation ──────────────────────────────────────────────

    [Theory]
    [InlineData(0)]   // zero
    [InlineData(-1)]  // negative
    public async Task CreatePayment_WhenAmountIsInvalid_Returns422(int amount)
    {
        var request = ValidRequest with { Amount = amount };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── POST — CVV validation ─────────────────────────────────────────────────

    [Theory]
    [InlineData("123")]   // 3 digits
    [InlineData("1234")]  // 4 digits
    [InlineData("0123")]  // leading zero — must be string, not int
    public async Task CreatePayment_WhenCvvIsValid_Returns200(string cvv)
    {
        var bankResponse = new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });
        var request = ValidRequest with { Cvv = cvv };
        var response = await BuildClient(new FakeBankClient(bankResponse)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("12")]      // 2 chars — too short
    [InlineData("12345")]   // 5 chars — too long
    [InlineData("12a")]     // non-numeric
    [InlineData("")]        // empty
    public async Task CreatePayment_WhenCvvIsInvalid_Returns422(string cvv)
    {
        var request = ValidRequest with { Cvv = cvv };
        var response = await BuildClient(new FakeBankClient(new BankClientResult.Unavailable())).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // ── POST — validation error bodies ───────────────────────────────────────

    [Fact]
    public async Task CreatePayment_WhenValidationFails_Returns422WithErrorDetails()
    {
        var request = ValidRequest with { CardNumber = "abc" };
        var client = BuildClient(new FakeBankClient(new BankClientResult.Unavailable()));

        var response = await client.PostAsJsonAsync("/api/Payments", request);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey("CardNumber");
    }

    [Fact]
    public async Task CreatePayment_WhenMultipleFieldsInvalid_Returns422WithAllErrors()
    {
        var request = new PaymentRequest
        {
            CardNumber = "abc",
            ExpiryMonth = 0,
            ExpiryYear = DateTime.UtcNow.Year - 1,
            Currency = "INVALID",
            Amount = -1,
            Cvv = "x"
        };
        var client = BuildClient(new FakeBankClient(new BankClientResult.Unavailable()));

        var response = await client.PostAsJsonAsync("/api/Payments", request);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        problem!.Errors.Count.Should().BeGreaterThan(3);
    }

    // ── GET ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetPayment_ReturnsAllFields()
    {
        var paymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Authorized,
            CardNumber = "8877",
            ExpiryMonth = 6,
            ExpiryYear = 2030,
            Amount = 500,
            Currency = "GBP",
            PaymentDate = paymentDate,
            CreatedAt = DateTimeOffset.UtcNow
        };

        var repo = new PaymentsRepository();
        repo.Add(payment);
        var client = BuildClientWithRepository(repo);

        var response = await client.GetAsync($"/api/Payments/{payment.Id}");
        var paymentResponse = await response.Content.ReadFromJsonAsync<PaymentResponse>();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Id.Should().Be(payment.Id);
        paymentResponse.Status.Should().Be(payment.Status);
        paymentResponse.CardNumberLastFour.Should().Be(payment.CardNumber);
        paymentResponse.ExpiryMonth.Should().Be(payment.ExpiryMonth);
        paymentResponse.ExpiryYear.Should().Be(payment.ExpiryYear);
        paymentResponse.Amount.Should().Be(payment.Amount);
        paymentResponse.Currency.Should().Be(payment.Currency);
    }

    [Fact]
    public async Task GetPayment_WhenNotFound_Returns404WithProblemDetails()
    {
        var id = Guid.NewGuid();
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", TestApiKey);

        var response = await client.GetAsync($"/api/Payments/{id}");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(StatusCodes.Status404NotFound);
        problem.Detail.Should().Contain(id.ToString());
    }

    [Fact]
    public async Task GetPayment_WhenIdIsNotAGuid_Returns400WithProblemDetails()
    {
        var client = new WebApplicationFactory<Program>().CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", TestApiKey);

        var response = await client.GetAsync("/api/Payments/not-a-guid");
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        problem.Should().NotBeNull();
        problem!.Status.Should().Be(StatusCodes.Status400BadRequest);
        problem.Detail.Should().Contain("not-a-guid");
    }
}
