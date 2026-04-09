using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Tests;

public class FakeBankClient : IBankClient
{
    private readonly BankPaymentResponse? _response;

    public FakeBankClient(BankPaymentResponse? response)
    {
        _response = response;
    }

    public Task<BankPaymentResponse?> SendAsync(BankPaymentRequest request) =>
        Task.FromResult(_response);
}

public class PaymentsControllerTests
{
    private static readonly PaymentRequest ValidRequest = new()
    {
        CardNumber = "22224053432488877",
        ExpiryMonth = 1,
        ExpiryYear = 2030,
        Currency = "GBP",
        Amount = 100,
        Cvv = "123"
    };

    private static HttpClient BuildClient(IBankClient bankClient)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
                builder.ConfigureServices(services =>
                {
                    services.AddSingleton(bankClient);
                }))
            .CreateClient();
    }

    [Fact]
    public async Task CreatePayment_WhenBankAuthorizes_ReturnsAuthorizedPayment()
    {
        // Arrange
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
        var client = BuildClient(new FakeBankClient(bankResponse));

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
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
    public async Task CreatePayment_WhenBankDeclines_ReturnsDeclinedPayment()
    {
        // Arrange
        var bankResponse = new BankPaymentResponse { Authorized = false, AuthorizationCode = string.Empty };
        var client = BuildClient(new FakeBankClient(bankResponse));

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Status.Should().Be(PaymentStatus.Declined);
    }

    [Fact]
    public async Task CreatePayment_WhenBankUnavailable_Returns502()
    {
        // Arrange
        var client = BuildClient(new FakeBankClient(null));

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
    }

    [Fact]
    public async Task RetrievesAPaymentSuccessfully()
    {
        // Arrange
        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            ExpiryYear = 2027,
            ExpiryMonth = 6,
            Amount = 500,
            CardNumberLastFour = 1234,
            Currency = "GBP"
        };

        var paymentsRepository = new PaymentsRepository();
        paymentsRepository.Add(payment);

        var webApplicationFactory = new WebApplicationFactory<Program>();
        var client = webApplicationFactory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IPaymentsRepository>(paymentsRepository);
            }))
            .CreateClient();

        // Act
        var response = await client.GetAsync($"/api/Payments/{payment.Id}");
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Id.Should().Be(payment.Id);
        paymentResponse.CardNumberLastFour.Should().Be(payment.CardNumberLastFour);
        paymentResponse.Amount.Should().Be(payment.Amount);
        paymentResponse.Currency.Should().Be(payment.Currency);
    }

    [Fact]
    public async Task CreatePayment_ResponseContainsCorrectLastFourDigits()
    {
        // Arrange
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
        var client = BuildClient(new FakeBankClient(bankResponse));

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        paymentResponse!.CardNumberLastFour.Should().Be(8877);
    }

    [Fact]
    public async Task CreatePayment_WhenBankDeclines_ReturnsDeclinedPaymentWithAllFields()
    {
        // Arrange
        var bankResponse = new BankPaymentResponse { Authorized = false, AuthorizationCode = string.Empty };
        var client = BuildClient(new FakeBankClient(bankResponse));

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Id.Should().NotBeEmpty();
        paymentResponse.Status.Should().Be(PaymentStatus.Declined);
        paymentResponse.CardNumberLastFour.Should().Be(8877);
        paymentResponse.Currency.Should().Be(ValidRequest.Currency);
        paymentResponse.Amount.Should().Be(ValidRequest.Amount);
        paymentResponse.ExpiryMonth.Should().Be(ValidRequest.ExpiryMonth);
        paymentResponse.ExpiryYear.Should().Be(ValidRequest.ExpiryYear);
    }

    [Fact]
    public async Task CreatePayment_ThenRetrieve_ReturnsStoredPayment()
    {
        // Arrange
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
        var client = BuildClient(new FakeBankClient(bankResponse));

        // Act — create
        var createResponse = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var created = await createResponse.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Act — retrieve
        var getResponse = await client.GetAsync($"/api/Payments/{created!.Id}");
        var retrieved = await getResponse.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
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

    // --- Card number validation ---

    [Theory]
    [InlineData("12345678901234")]         // 14 chars — minimum valid
    [InlineData("1234567890123456789")]    // 19 chars — maximum valid
    public async Task CreatePayment_WhenCardNumberIsAtBoundary_Returns200(string cardNumber)
    {
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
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
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // --- Expiry month validation ---

    [Theory]
    [InlineData(0)]   // below range
    [InlineData(13)]  // above range
    public async Task CreatePayment_WhenExpiryMonthIsInvalid_Returns422(int month)
    {
        var request = ValidRequest with { ExpiryMonth = month };
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // --- Expiry year validation ---

    [Fact]
    public async Task CreatePayment_WhenExpiryYearIsInPast_Returns422()
    {
        var request = ValidRequest with { ExpiryYear = DateTime.UtcNow.Year - 1 };
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CreatePayment_WhenCardExpiredThisYear_Returns422()
    {
        // Same year but a past month makes the combination expired
        var request = ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month - 1 < 1 ? 1 : DateTime.UtcNow.Month - 1
        };

        // Only run if we're not in January (can't go to a previous month otherwise)
        if (DateTime.UtcNow.Month == 1) return;

        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // --- Currency validation ---

    [Theory]
    [InlineData("JPY")]   // valid ISO code but not in allowed list
    [InlineData("US")]    // too short
    [InlineData("USDD")]  // too long
    [InlineData("usd")]   // lowercase
    [InlineData("")]      // empty
    public async Task CreatePayment_WhenCurrencyIsInvalid_Returns422(string currency)
    {
        var request = ValidRequest with { Currency = currency };
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    public async Task CreatePayment_WhenCurrencyIsAllowed_Returns200(string currency)
    {
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
        var request = ValidRequest with { Currency = currency };
        var response = await BuildClient(new FakeBankClient(bankResponse)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // --- Amount validation ---

    [Theory]
    [InlineData(0)]   // zero
    [InlineData(-1)]  // negative
    public async Task CreatePayment_WhenAmountIsInvalid_Returns422(int amount)
    {
        var request = ValidRequest with { Amount = amount };
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // --- Expiry — current month boundary ---

    [Fact]
    public async Task CreatePayment_WhenExpiryIsCurrentMonthAndYear_Returns422()
    {
        // Cards expiring this month are rejected because the validator compares
        // start-of-month (1st) against today, which is already past the 1st.
        var request = ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month
        };
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    // --- CVV validation ---

    [Fact]
    public async Task CreatePayment_WhenCvvHasLeadingZero_Returns200()
    {
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
        var request = ValidRequest with { Cvv = "0123" };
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
        var response = await BuildClient(new FakeBankClient(null)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Theory]
    [InlineData("123")]   // 3 digits
    [InlineData("1234")]  // 4 digits
    public async Task CreatePayment_WhenCvvIsValid_Returns200(string cvv)
    {
        var bankResponse = new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" };
        var request = ValidRequest with { Cvv = cvv };
        var response = await BuildClient(new FakeBankClient(bankResponse)).PostAsJsonAsync("/api/Payments", request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // --- GET ---

    [Fact]
    public async Task GetPayment_ReturnsAllFields()
    {
        // Arrange
        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Authorized,
            CardNumberLastFour = 8877,
            ExpiryMonth = 6,
            ExpiryYear = 2030,
            Amount = 500,
            Currency = "GBP"
        };

        var paymentsRepository = new PaymentsRepository();
        paymentsRepository.Add(payment);

        var client = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IPaymentsRepository>(paymentsRepository)))
            .CreateClient();

        // Act
        var response = await client.GetAsync($"/api/Payments/{payment.Id}");
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        paymentResponse.Should().NotBeNull();
        paymentResponse!.Id.Should().Be(payment.Id);
        paymentResponse.Status.Should().Be(payment.Status);
        paymentResponse.CardNumberLastFour.Should().Be(payment.CardNumberLastFour);
        paymentResponse.ExpiryMonth.Should().Be(payment.ExpiryMonth);
        paymentResponse.ExpiryYear.Should().Be(payment.ExpiryYear);
        paymentResponse.Amount.Should().Be(payment.Amount);
        paymentResponse.Currency.Should().Be(payment.Currency);
    }

    [Fact]
    public async Task Returns404IfPaymentNotFound()
    {
        // Arrange
        var client = new WebApplicationFactory<Program>().CreateClient();

        // Act
        var response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetPayment_WhenIdIsNotAGuid_Returns404()
    {
        var client = new WebApplicationFactory<Program>().CreateClient();
        var response = await client.GetAsync("/api/Payments/not-a-guid");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}