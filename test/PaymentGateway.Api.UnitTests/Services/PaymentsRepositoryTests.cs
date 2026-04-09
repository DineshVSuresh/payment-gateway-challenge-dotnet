using AwesomeAssertions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.UnitTests.Services;

public class PaymentsRepositoryTests
{
    // ── Get ───────────────────────────────────────────────────────────────────

    [Fact]
    public void Get_WhenPaymentExists_ReturnsIt()
    {
        var repo = new PaymentsRepository();
        var payment = new PostPaymentResponse { Id = Guid.NewGuid(), Currency = "GBP", Amount = 100 };
        repo.Add(payment);

        repo.Get(payment.Id).Should().Be(payment);
    }

    [Fact]
    public void Get_WhenIdNotFound_ReturnsNull()
    {
        var repo = new PaymentsRepository();

        repo.Get(Guid.NewGuid()).Should().BeNull();
    }

    [Fact]
    public void Get_WhenIdDoesNotMatchAnyStored_ReturnsNull()
    {
        var repo = new PaymentsRepository();
        repo.Add(new PostPaymentResponse { Id = Guid.NewGuid(), Currency = "GBP", Amount = 100 });

        repo.Get(Guid.NewGuid()).Should().BeNull();
    }

    // ── Add ───────────────────────────────────────────────────────────────────

    [Fact]
    public void Add_MultiplePayments_EachIsRetrievableById()
    {
        var repo = new PaymentsRepository();
        var p1 = new PostPaymentResponse { Id = Guid.NewGuid(), Currency = "GBP", Amount = 100 };
        var p2 = new PostPaymentResponse { Id = Guid.NewGuid(), Currency = "USD", Amount = 200 };

        repo.Add(p1);
        repo.Add(p2);

        repo.Get(p1.Id).Should().Be(p1);
        repo.Get(p2.Id).Should().Be(p2);
    }

    [Fact]
    public void Add_PreservesAllFields()
    {
        var repo = new PaymentsRepository();
        var payment = new PostPaymentResponse
        {
            Id = Guid.NewGuid(),
            Status = PaymentStatus.Authorized,
            CardNumberLastFour = 8877,
            ExpiryMonth = 6,
            ExpiryYear = 2030,
            Currency = "GBP",
            Amount = 500
        };

        repo.Add(payment);
        var retrieved = repo.Get(payment.Id);

        retrieved.Should().NotBeNull();
        retrieved!.Status.Should().Be(payment.Status);
        retrieved.CardNumberLastFour.Should().Be(payment.CardNumberLastFour);
        retrieved.ExpiryMonth.Should().Be(payment.ExpiryMonth);
        retrieved.ExpiryYear.Should().Be(payment.ExpiryYear);
        retrieved.Currency.Should().Be(payment.Currency);
        retrieved.Amount.Should().Be(payment.Amount);
    }
}
