using FluentValidation;

using PaymentGateway.Api.Models.Api;

namespace PaymentGateway.Api.Validators;

public class PaymentRequestValidator : AbstractValidator<PaymentRequest>
{
    private static readonly string[] AllowedCurrencies = ["USD", "GBP", "EUR"];

    public PaymentRequestValidator()
    {
        RuleFor(x => x.CardNumber)
            .NotEmpty().WithMessage("Card number is required.")
            .Length(14, 19).WithMessage("Card number must be between 14 and 19 characters long.")
            .Matches(@"^\d+$").WithMessage("Card number must only contain numeric characters.");

        RuleFor(x => x.ExpiryMonth)
            .NotEmpty().WithMessage("Expiry month is required.")
            .InclusiveBetween(1, 12).WithMessage("Expiry month must be between 1 and 12.");

        RuleFor(x => x.ExpiryYear)
            .NotEmpty().WithMessage("Expiry year is required.")
            .GreaterThanOrEqualTo(DateTime.UtcNow.Year).WithMessage("Expiry year must be in the future.");

        RuleFor(x => x)
            .Must(x => new DateOnly(x.ExpiryYear, x.ExpiryMonth, 1) > DateOnly.FromDateTime(DateTime.UtcNow))
            .When(x => x.ExpiryMonth is >= 1 and <= 12 && x.ExpiryYear >= DateTime.UtcNow.Year)
            .WithName("ExpiryDate")
            .WithMessage("Card has expired. The expiry month and year combination must be in the future.");

        RuleFor(x => x.Currency)
            .NotEmpty().WithMessage("Currency is required.")
            .Length(3).WithMessage("Currency must be 3 characters.")
            .Must(c => AllowedCurrencies.Contains(c)).WithMessage($"Currency must be one of: {string.Join(", ", AllowedCurrencies)}.");

        RuleFor(x => x.Amount)
            .NotEmpty().WithMessage("Amount is required.")
            .GreaterThan(0).WithMessage("Amount must be greater than zero. Amount is in minor currency units (e.g. 1050 = $10.50).");

        RuleFor(x => x.Cvv)
            .NotEmpty().WithMessage("CVV is required.")
            .Length(3, 4).WithMessage("CVV must be 3 or 4 characters long.")
            .Matches(@"^\d+$").WithMessage("CVV must only contain numeric characters.");

        RuleFor(x => x.PaymentDate)
            .NotEqual(default(DateTimeOffset)).WithMessage("Payment date is required.")
            .LessThanOrEqualTo(_ => DateTimeOffset.UtcNow).WithMessage("Payment date cannot be in the future.");
    }
}
