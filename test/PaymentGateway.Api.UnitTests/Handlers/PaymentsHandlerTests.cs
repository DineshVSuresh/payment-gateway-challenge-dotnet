using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Models.Bank;
using PaymentGateway.Api.Models.Entities;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.UnitTests.Handlers;

public class PaymentsHandlerTests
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

    private static (PaymentsHandler handler, PaymentsRepository repo, Mock<IBankClient> bankClientMock) Build(
        BankPaymentResponse? bankResponse)
    {
        var bankClientMock = new Mock<IBankClient>();
        bankClientMock
            .Setup(b => b.SendAsync(It.IsAny<BankPaymentRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(bankResponse);

        var repo = new PaymentsRepository();
        var handler = new PaymentsHandler(bankClientMock.Object, repo, NullLogger<PaymentsHandler>.Instance);

        return (handler, repo, bankClientMock);
    }

    // ── CreatePaymentAsync — status mapping ───────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_WhenBankAuthorizes_ReturnsAuthorizedPayment()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result.Should().NotBeNull();
        result!.Status.Should().Be(PaymentStatus.Authorized);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankDeclines_ReturnsDeclinedPayment()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = false, AuthorizationCode = "" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result.Should().NotBeNull();
        result!.Status.Should().Be(PaymentStatus.Declined);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankUnavailable_ReturnsNull()
    {
        var (handler, _, _) = Build(null);

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result.Should().BeNull();
    }

    // ── CreatePaymentAsync — response fields ──────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_ReturnsCorrectLastFourDigits()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result!.CardNumberLastFour.Should().Be("8877");
    }

    [Fact]
    public async Task CreatePaymentAsync_MapsRequestFieldsToResponse()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result!.ExpiryMonth.Should().Be(ValidRequest.ExpiryMonth);
        result.ExpiryYear.Should().Be(ValidRequest.ExpiryYear);
        result.Currency.Should().Be(ValidRequest.Currency);
        result.Amount.Should().Be(ValidRequest.Amount);
    }

    [Fact]
    public async Task CreatePaymentAsync_AssignsNonEmptyId()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result!.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreatePaymentAsync_EachCall_AssignsUniqueId()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var r1 = await handler.CreatePaymentAsync(ValidRequest);
        var r2 = await handler.CreatePaymentAsync(ValidRequest);

        r1!.Id.Should().NotBe(r2!.Id);
    }

    // ── CreatePaymentAsync — storage ──────────────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_WhenAuthorized_StoresPaymentInRepository()
    {
        var (handler, repo, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        repo.Get(result!.Id).Should().NotBeNull();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenDeclined_StoresPaymentInRepository()
    {
        var (handler, repo, _) = Build(new BankPaymentResponse { Authorized = false, AuthorizationCode = "" });

        var result = await handler.CreatePaymentAsync(ValidRequest);

        repo.Get(result!.Id).Should().NotBeNull();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankUnavailable_DoesNotStoreAnything()
    {
        var (handler, repo, _) = Build(null);

        await handler.CreatePaymentAsync(ValidRequest);

        repo.Payments.Should().BeEmpty();
    }

    // ── CreatePaymentAsync — bank request ─────────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_SendsCorrectCardNumberToBank()
    {
        var (handler, _, bankClientMock) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        await handler.CreatePaymentAsync(ValidRequest);

        bankClientMock.Verify(b => b.SendAsync(
            It.Is<BankPaymentRequest>(r => r.CardNumber == ValidRequest.CardNumber),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreatePaymentAsync_FormatsExpiryDateAsMmSlashYyyy()
    {
        var (handler, _, bankClientMock) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        await handler.CreatePaymentAsync(ValidRequest);

        // ExpiryMonth = 1, ExpiryYear = 2030 → "01/2030"
        bankClientMock.Verify(b => b.SendAsync(
            It.Is<BankPaymentRequest>(r => r.ExpiryDate == "01/2030"),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreatePaymentAsync_SendsCorrectCurrencyAmountAndCvvToBank()
    {
        var (handler, _, bankClientMock) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        await handler.CreatePaymentAsync(ValidRequest);

        bankClientMock.Verify(b => b.SendAsync(
            It.Is<BankPaymentRequest>(r =>
                r.Currency == ValidRequest.Currency &&
                r.Amount == ValidRequest.Amount &&
                r.Cvv == ValidRequest.Cvv),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── GetPaymentAsync ───────────────────────────────────────────────────────

    [Fact]
    public async Task GetPaymentAsync_WhenPaymentExists_ReturnsIt()
    {
        var (handler, repo, _) = Build(null);
        var payment = new Payment { Id = Guid.NewGuid(), Currency = "GBP", Amount = 100 };
        repo.Add(payment);

        var result = await handler.GetPaymentAsync(payment.Id);

        result.Should().NotBeNull();
        result!.Id.Should().Be(payment.Id);
    }

    [Fact]
    public async Task GetPaymentAsync_WhenPaymentNotFound_ReturnsNull()
    {
        var (handler, _, _) = Build(null);

        var result = await handler.GetPaymentAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [Fact]
    public async Task GetPaymentAsync_AfterCreate_ReturnsStoredPayment()
    {
        var (handler, _, _) = Build(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

        var created = await handler.CreatePaymentAsync(ValidRequest);
        var retrieved = await handler.GetPaymentAsync(created!.Id);

        retrieved.Should().NotBeNull();
        retrieved!.Id.Should().Be(created.Id);
        retrieved.Status.Should().Be(created.Status);
        retrieved.CardNumberLastFour.Should().Be(created.CardNumberLastFour);
    }
}
