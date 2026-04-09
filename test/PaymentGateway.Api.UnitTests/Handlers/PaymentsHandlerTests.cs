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
        Cvv = "123",
        PaymentDate = DateTimeOffset.UtcNow.AddMinutes(-5)
    };

    private static (PaymentsHandler handler, PaymentsRepository repo, Mock<IBankClient> bankClientMock) Build(
        BankClientResult bankResult)
    {
        var bankClientMock = new Mock<IBankClient>();
        bankClientMock
            .Setup(b => b.SendAsync(It.IsAny<BankPaymentRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(bankResult);

        var repo = new PaymentsRepository();
        var handler = new PaymentsHandler(bankClientMock.Object, repo, NullLogger<PaymentsHandler>.Instance);

        return (handler, repo, bankClientMock);
    }

    private static BankClientResult Authorized() =>
        new BankClientResult.Success(new BankPaymentResponse { Authorized = true, AuthorizationCode = "auth-123" });

    private static BankClientResult Declined() =>
        new BankClientResult.Success(new BankPaymentResponse { Authorized = false, AuthorizationCode = "" });

    // ── CreatePaymentAsync — status mapping ───────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_WhenBankAuthorizes_ReturnsAuthorizedPayment()
    {
        var (handler, _, _) = Build(Authorized());

        var result = await handler.CreatePaymentAsync(ValidRequest);

        var success = result.Should().BeOfType<CreatePaymentResult.Success>().Subject;
        success.Payment.Status.Should().Be(PaymentStatus.Authorized);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankDeclines_ReturnsDeclinedPayment()
    {
        var (handler, _, _) = Build(Declined());

        var result = await handler.CreatePaymentAsync(ValidRequest);

        var success = result.Should().BeOfType<CreatePaymentResult.Success>().Subject;
        success.Payment.Status.Should().Be(PaymentStatus.Declined);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankUnavailable_ReturnsBankUnavailable()
    {
        var (handler, _, _) = Build(new BankClientResult.Unavailable());

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result.Should().BeOfType<CreatePaymentResult.BankUnavailable>();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankTimedOut_ReturnsBankTimedOut()
    {
        var (handler, _, _) = Build(new BankClientResult.TimedOut());

        var result = await handler.CreatePaymentAsync(ValidRequest);

        result.Should().BeOfType<CreatePaymentResult.BankTimedOut>();
    }

    // ── CreatePaymentAsync — response fields ──────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_ReturnsCorrectLastFourDigits()
    {
        var (handler, _, _) = Build(Authorized());

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        result.Payment.CardNumberLastFour.Should().Be("8877");
    }

    [Fact]
    public async Task CreatePaymentAsync_MapsRequestFieldsToResponse()
    {
        var (handler, _, _) = Build(Authorized());

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        result.Payment.ExpiryMonth.Should().Be(ValidRequest.ExpiryMonth);
        result.Payment.ExpiryYear.Should().Be(ValidRequest.ExpiryYear);
        result.Payment.Currency.Should().Be(ValidRequest.Currency);
        result.Payment.Amount.Should().Be(ValidRequest.Amount);
        result.Payment.PaymentDate.Should().Be(ValidRequest.PaymentDate);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenCardNumberIs14Digits_ExtractsCorrectLastFour()
    {
        var (handler, _, _) = Build(Authorized());
        var request = ValidRequest with { CardNumber = "12345678901234" }; // minimum length

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(request);

        result.Payment.CardNumberLastFour.Should().Be("1234");
    }

    [Fact]
    public async Task CreatePaymentAsync_SetsCreatedAtToApproximatelyNow()
    {
        var (handler, _, _) = Build(Authorized());
        var before = DateTimeOffset.UtcNow;

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        result.Payment.CreatedAt.Should().BeOnOrAfter(before);
        result.Payment.CreatedAt.Should().BeOnOrBefore(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task CreatePaymentAsync_AssignsNonEmptyId()
    {
        var (handler, _, _) = Build(Authorized());

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        result.Payment.Id.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenRequestsHaveDifferentPaymentDates_AssignsUniqueIds()
    {
        var (handler, _, _) = Build(Authorized());
        var r1Request = ValidRequest with { PaymentDate = DateTimeOffset.UtcNow.AddMinutes(-10) };
        var r2Request = ValidRequest with { PaymentDate = DateTimeOffset.UtcNow.AddMinutes(-5) };

        var r1 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(r1Request);
        var r2 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(r2Request);

        r1.Payment.Id.Should().NotBe(r2.Payment.Id);
    }

    // ── CreatePaymentAsync — storage ──────────────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_WhenAuthorized_StoresPaymentInRepository()
    {
        var (handler, repo, _) = Build(Authorized());

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        (await repo.GetAsync(result.Payment.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenDeclined_StoresPaymentInRepository()
    {
        var (handler, repo, _) = Build(Declined());

        var result = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        (await repo.GetAsync(result.Payment.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankUnavailable_DoesNotStoreAnything()
    {
        var (handler, repo, _) = Build(new BankClientResult.Unavailable());

        await handler.CreatePaymentAsync(ValidRequest);

        repo.Payments.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenBankTimedOut_DoesNotStoreAnything()
    {
        var (handler, repo, _) = Build(new BankClientResult.TimedOut());

        await handler.CreatePaymentAsync(ValidRequest);

        repo.Payments.Should().BeEmpty();
    }

    // ── CreatePaymentAsync — idempotency ─────────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_WhenDuplicateRequest_ReturnsSamePaymentId()
    {
        var (handler, _, _) = Build(Authorized());

        var r1 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);
        var r2 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);

        r2.Payment.Id.Should().Be(r1.Payment.Id);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenDuplicateRequest_DoesNotCallBankAgain()
    {
        var (handler, _, bankClientMock) = Build(Authorized());

        await handler.CreatePaymentAsync(ValidRequest);
        await handler.CreatePaymentAsync(ValidRequest);

        bankClientMock.Verify(b => b.SendAsync(It.IsAny<BankPaymentRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenAmountDiffers_CreatesNewPayment()
    {
        var (handler, _, _) = Build(Authorized());

        var r1 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);
        var r2 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest with { Amount = 999 });

        r2.Payment.Id.Should().NotBe(r1.Payment.Id);
    }

    [Fact]
    public async Task CreatePaymentAsync_WhenPaymentDateDiffers_CreatesNewPayment()
    {
        var (handler, _, _) = Build(Authorized());

        var r1 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);
        var r2 = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest with { PaymentDate = ValidRequest.PaymentDate.AddMinutes(-1) });

        r2.Payment.Id.Should().NotBe(r1.Payment.Id);
    }

    // ── CreatePaymentAsync — bank request ─────────────────────────────────────

    [Fact]
    public async Task CreatePaymentAsync_SendsCorrectCardNumberToBank()
    {
        var (handler, _, bankClientMock) = Build(Authorized());

        await handler.CreatePaymentAsync(ValidRequest);

        bankClientMock.Verify(b => b.SendAsync(
            It.Is<BankPaymentRequest>(r => r.CardNumber == ValidRequest.CardNumber),
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreatePaymentAsync_FormatsExpiryDateAsMmSlashYyyy()
    {
        var (handler, _, bankClientMock) = Build(Authorized());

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
        var (handler, _, bankClientMock) = Build(Authorized());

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
        var (handler, repo, _) = Build(new BankClientResult.Unavailable());
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Authorized,
            CardNumber = "8877",
            ExpiryMonth = 6,
            ExpiryYear = 2030,
            Currency = "GBP",
            Amount = 100,
            PaymentDate = DateTimeOffset.UtcNow.AddMinutes(-5),
            CreatedAt = DateTimeOffset.UtcNow
        };
        repo.Add(payment);

        var result = await handler.GetPaymentAsync(payment.Id);

        var found = result.Should().BeOfType<GetPaymentResult.Found>().Subject;
        found.Payment.Id.Should().Be(payment.Id);
    }

    [Fact]
    public async Task GetPaymentAsync_WhenPaymentNotFound_ReturnsNotFound()
    {
        var (handler, _, _) = Build(new BankClientResult.Unavailable());

        var result = await handler.GetPaymentAsync(Guid.NewGuid());

        result.Should().BeOfType<GetPaymentResult.NotFound>();
    }

    [Fact]
    public async Task GetPaymentAsync_AfterCreate_ReturnsStoredPayment()
    {
        var (handler, _, _) = Build(Authorized());

        var created = (CreatePaymentResult.Success) await handler.CreatePaymentAsync(ValidRequest);
        var result = await handler.GetPaymentAsync(created.Payment.Id);

        var found = result.Should().BeOfType<GetPaymentResult.Found>().Subject;
        found.Payment.Id.Should().Be(created.Payment.Id);
        found.Payment.Status.Should().Be(created.Payment.Status);
        found.Payment.CardNumberLastFour.Should().Be(created.Payment.CardNumberLastFour);
    }
}
