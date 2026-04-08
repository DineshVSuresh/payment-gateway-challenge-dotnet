using System.Net;
using System.Net.Http.Json;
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
    private static readonly PostPaymentRequest ValidRequest = new()
    {
        CardNumberLastFour = 8877,
        ExpiryMonth = 4,
        ExpiryYear = 2025,
        Currency = "GBP",
        Amount = 100,
        Cvv = 123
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
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(paymentResponse);
        Assert.NotEqual(Guid.Empty, paymentResponse.Id);
        Assert.Equal(PaymentStatus.Authorized, paymentResponse.Status);
        Assert.Equal(ValidRequest.Currency, paymentResponse.Currency);
        Assert.Equal(ValidRequest.Amount, paymentResponse.Amount);
        Assert.Equal(ValidRequest.ExpiryMonth, paymentResponse.ExpiryMonth);
        Assert.Equal(ValidRequest.ExpiryYear, paymentResponse.ExpiryYear);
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
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(paymentResponse);
        Assert.Equal(PaymentStatus.Declined, paymentResponse.Status);
    }

    [Fact]
    public async Task CreatePayment_WhenBankUnavailable_ReturnsRejectedPayment()
    {
        // Arrange
        var client = BuildClient(new FakeBankClient(null));

        // Act
        var response = await client.PostAsJsonAsync("/api/Payments", ValidRequest);
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(paymentResponse);
        Assert.Equal(PaymentStatus.Rejected, paymentResponse.Status);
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
                services.AddSingleton(paymentsRepository);
            }))
            .CreateClient();

        // Act
        var response = await client.GetAsync($"/api/Payments/{payment.Id}");
        var paymentResponse = await response.Content.ReadFromJsonAsync<PostPaymentResponse>();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(paymentResponse);
        Assert.Equal(payment.Id, paymentResponse.Id);
        Assert.Equal(payment.CardNumberLastFour, paymentResponse.CardNumberLastFour);
        Assert.Equal(payment.Amount, paymentResponse.Amount);
        Assert.Equal(payment.Currency, paymentResponse.Currency);
    }

    [Fact]
    public async Task Returns404IfPaymentNotFound()
    {
        // Arrange
        var webApplicationFactory = new WebApplicationFactory<Program>();
        var client = webApplicationFactory.CreateClient();

        // Act
        var response = await client.GetAsync($"/api/Payments/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}