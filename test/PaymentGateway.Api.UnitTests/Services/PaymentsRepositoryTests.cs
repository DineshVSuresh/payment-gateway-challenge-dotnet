using AwesomeAssertions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Entities;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.UnitTests.Services;

public class PaymentsRepositoryTests
{
    private static readonly DateTimeOffset DefaultPaymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);

    private static Payment APayment(
        Guid? id = null,
        string cardNumber = "8877",
        int amount = 100,
        DateTimeOffset? paymentDate = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        Status = PaymentStatus.Authorized,
        CardNumber = cardNumber,
        ExpiryMonth = 6,
        ExpiryYear = 2030,
        Currency = "GBP",
        Amount = amount,
        PaymentDate = paymentDate ?? DefaultPaymentDate,
        CreatedAt = DateTimeOffset.UtcNow
    };

    // ── GetAsync ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetAsync_WhenPaymentExists_ReturnsIt()
    {
        var repo = new PaymentsRepository();
        var payment = APayment();
        repo.Add(payment);

        (await repo.GetAsync(payment.Id)).Should().Be(payment);
    }

    [Fact]
    public async Task GetAsync_WhenIdNotFound_ReturnsNull()
    {
        var repo = new PaymentsRepository();

        (await repo.GetAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task GetAsync_WhenIdDoesNotMatchAnyStored_ReturnsNull()
    {
        var repo = new PaymentsRepository();
        repo.Add(APayment());

        (await repo.GetAsync(Guid.NewGuid())).Should().BeNull();
    }

    // ── FindDuplicateAsync ────────────────────────────────────────────────────

    [Fact]
    public async Task FindDuplicateAsync_WhenMatchingPaymentExists_ReturnsIt()
    {
        var repo = new PaymentsRepository();
        var paymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);
        var payment = APayment(cardNumber: "8877", amount: 100, paymentDate: paymentDate);
        repo.Add(payment);

        (await repo.FindDuplicateAsync("8877", 100, paymentDate)).Should().Be(payment);
    }

    [Fact]
    public async Task FindDuplicateAsync_WhenAmountDiffers_ReturnsNull()
    {
        var repo = new PaymentsRepository();
        var paymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);
        repo.Add(APayment(cardNumber: "8877", amount: 100, paymentDate: paymentDate));

        (await repo.FindDuplicateAsync("8877", 999, paymentDate)).Should().BeNull();
    }

    [Fact]
    public async Task FindDuplicateAsync_WhenPaymentDateDiffers_ReturnsNull()
    {
        var repo = new PaymentsRepository();
        var paymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);
        repo.Add(APayment(cardNumber: "8877", amount: 100, paymentDate: paymentDate));

        (await repo.FindDuplicateAsync("8877", 100, paymentDate.AddMinutes(-1))).Should().BeNull();
    }

    [Fact]
    public async Task FindDuplicateAsync_WhenCardNumberDiffers_ReturnsNull()
    {
        var repo = new PaymentsRepository();
        var paymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);
        repo.Add(APayment(cardNumber: "8877", amount: 100, paymentDate: paymentDate));

        (await repo.FindDuplicateAsync("1234", 100, paymentDate)).Should().BeNull();
    }

    // ── Add ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Add_MultiplePayments_EachIsRetrievableById()
    {
        var repo = new PaymentsRepository();
        var p1 = APayment(amount: 100);
        var p2 = APayment(amount: 200);

        repo.Add(p1);
        repo.Add(p2);

        (await repo.GetAsync(p1.Id)).Should().Be(p1);
        (await repo.GetAsync(p2.Id)).Should().Be(p2);
    }

    [Fact]
    public async Task Add_PreservesAllFields()
    {
        var repo = new PaymentsRepository();
        var paymentDate = DateTimeOffset.UtcNow.AddMinutes(-5);
        var createdAt = DateTimeOffset.UtcNow;
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Authorized,
            CardNumber = "8877",
            ExpiryMonth = 6,
            ExpiryYear = 2030,
            Currency = "GBP",
            Amount = 500,
            PaymentDate = paymentDate,
            CreatedAt = createdAt
        };

        repo.Add(payment);
        var retrieved = await repo.GetAsync(payment.Id);

        retrieved.Should().NotBeNull();
        retrieved!.Status.Should().Be(payment.Status);
        retrieved.CardNumber.Should().Be(payment.CardNumber);
        retrieved.ExpiryMonth.Should().Be(payment.ExpiryMonth);
        retrieved.ExpiryYear.Should().Be(payment.ExpiryYear);
        retrieved.Currency.Should().Be(payment.Currency);
        retrieved.Amount.Should().Be(payment.Amount);
        retrieved.PaymentDate.Should().Be(payment.PaymentDate);
        retrieved.CreatedAt.Should().Be(payment.CreatedAt);
    }
}
