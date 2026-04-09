using AwesomeAssertions;

using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Validators;

namespace PaymentGateway.Api.UnitTests.Validators;

public class PaymentRequestValidatorTests
{
    private readonly PaymentRequestValidator _validator = new();

    // A request that is valid at the time of writing — year+1 ensures expiry is always in the future.
    private static readonly PaymentRequest ValidRequest = new()
    {
        CardNumber = "22224053432488877",
        ExpiryMonth = 6,
        ExpiryYear = DateTime.UtcNow.Year + 1,
        Currency = "GBP",
        Amount = 100,
        Cvv = "123",
        PaymentDate = DateTimeOffset.UtcNow.AddMinutes(-5)
    };

    // ── Full valid request ────────────────────────────────────────────────────

    [Fact]
    public void ValidRequest_PassesAllValidation()
    {
        var result = _validator.Validate(ValidRequest);
        result.IsValid.Should().BeTrue();
    }

    // ── Card number ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData("12345678901234")]         // 14 chars — minimum valid
    [InlineData("1234567890123456789")]    // 19 chars — maximum valid
    public void CardNumber_AtBoundaryLength_IsValid(string cardNumber)
    {
        var result = _validator.Validate(ValidRequest with { CardNumber = cardNumber });
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]                        // empty
    [InlineData("1234567890123")]           // 13 chars — too short
    [InlineData("12345678901234567890")]    // 20 chars — too long
    [InlineData("2222405343248abc")]        // non-numeric
    public void CardNumber_WhenInvalid_FailsWithCardNumberError(string cardNumber)
    {
        var result = _validator.Validate(ValidRequest with { CardNumber = cardNumber });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "CardNumber");
    }

    // ── Expiry month ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData(1)]   // minimum valid
    [InlineData(12)]  // maximum valid
    public void ExpiryMonth_AtBoundary_IsValid(int month)
    {
        var result = _validator.Validate(ValidRequest with { ExpiryMonth = month });
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]   // below range
    [InlineData(13)]  // above range
    public void ExpiryMonth_OutOfRange_FailsWithExpiryMonthError(int month)
    {
        var result = _validator.Validate(ValidRequest with { ExpiryMonth = month });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ExpiryMonth");
    }

    // ── Expiry year ───────────────────────────────────────────────────────────

    [Fact]
    public void ExpiryYear_WhenInPast_FailsWithExpiryYearError()
    {
        var result = _validator.Validate(ValidRequest with { ExpiryYear = DateTime.UtcNow.Year - 1 });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ExpiryYear");
    }

    [Fact]
    public void ExpiryYear_WhenFarFuture_IsValid()
    {
        var result = _validator.Validate(ValidRequest with { ExpiryYear = DateTime.UtcNow.Year + 5 });
        result.IsValid.Should().BeTrue();
    }

    // ── Cross-field expiry date ───────────────────────────────────────────────

    [Fact]
    public void Expiry_WhenCurrentMonthAndYear_FailsWithExpiryDateError()
    {
        var result = _validator.Validate(ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month
        });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ExpiryDate");
    }

    [Fact]
    public void Expiry_WhenPastMonthInCurrentYear_FailsWithExpiryDateError()
    {
        if (DateTime.UtcNow.Month == 1) return; // no previous month in January

        var result = _validator.Validate(ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month - 1
        });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "ExpiryDate");
    }

    [Fact]
    public void Expiry_WhenFutureMonthInCurrentYear_IsValid()
    {
        if (DateTime.UtcNow.Month == 12) return; // no next month in December

        var result = _validator.Validate(ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year,
            ExpiryMonth = DateTime.UtcNow.Month + 1
        });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Expiry_WhenAnyMonthInFutureYear_IsValid()
    {
        // January of next year is always in the future regardless of current month
        var result = _validator.Validate(ValidRequest with
        {
            ExpiryYear = DateTime.UtcNow.Year + 1,
            ExpiryMonth = 1
        });
        result.IsValid.Should().BeTrue();
    }

    // ── Currency ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("USD")]
    [InlineData("GBP")]
    [InlineData("EUR")]
    public void Currency_WhenAllowed_IsValid(string currency)
    {
        var result = _validator.Validate(ValidRequest with { Currency = currency });
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]      // empty
    [InlineData("US")]    // too short
    [InlineData("USDD")]  // too long
    [InlineData("usd")]   // lowercase — not in allow-list
    [InlineData("JPY")]   // valid ISO but not allowed
    public void Currency_WhenInvalid_FailsWithCurrencyError(string currency)
    {
        var result = _validator.Validate(ValidRequest with { Currency = currency });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Currency");
    }

    // ── Amount ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]   // zero
    [InlineData(-1)]  // negative
    public void Amount_WhenNotPositive_FailsWithAmountError(int amount)
    {
        var result = _validator.Validate(ValidRequest with { Amount = amount });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Amount");
    }

    [Fact]
    public void Amount_WhenPositive_IsValid()
    {
        var result = _validator.Validate(ValidRequest with { Amount = 1 });
        result.IsValid.Should().BeTrue();
    }

    // ── CVV ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("123")]   // 3 digits
    [InlineData("1234")]  // 4 digits
    [InlineData("0123")]  // leading zero — must be string, not int
    public void Cvv_WhenValid_IsValid(string cvv)
    {
        var result = _validator.Validate(ValidRequest with { Cvv = cvv });
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]       // empty
    [InlineData("12")]     // 2 chars — too short
    [InlineData("12345")]  // 5 chars — too long
    [InlineData("12a")]    // non-numeric
    public void Cvv_WhenInvalid_FailsWithCvvError(string cvv)
    {
        var result = _validator.Validate(ValidRequest with { Cvv = cvv });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Cvv");
    }

    // ── Payment date ──────────────────────────────────────────────────────────

    [Fact]
    public void PaymentDate_WhenInPast_IsValid()
    {
        var result = _validator.Validate(ValidRequest with { PaymentDate = DateTimeOffset.UtcNow.AddDays(-1) });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void PaymentDate_WhenDefault_FailsWithPaymentDateError()
    {
        var result = _validator.Validate(ValidRequest with { PaymentDate = default });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "PaymentDate");
    }

    [Fact]
    public void PaymentDate_WhenInFuture_FailsWithPaymentDateError()
    {
        var result = _validator.Validate(ValidRequest with { PaymentDate = DateTimeOffset.UtcNow.AddDays(1) });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "PaymentDate");
    }

    // ── Multiple errors ───────────────────────────────────────────────────────

    [Fact]
    public void AllFieldsInvalid_ReturnsMultipleErrors()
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

        var result = _validator.Validate(request);
        result.IsValid.Should().BeFalse();
        result.Errors.Count.Should().BeGreaterThan(3);
    }
}
