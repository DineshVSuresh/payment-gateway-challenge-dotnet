using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Models.Entities;

namespace PaymentGateway.Api.Services;

public class PaymentsRepository : IPaymentsRepository
{
    public List<Payment> Payments = new();
    
    public void Add(Payment payment)
    {
        Payments.Add(payment);
    }

    public Task<Payment?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Payments.FirstOrDefault(p => p.Id == id));
    }

    public Task<Payment?> FindDuplicateAsync(string cardNumber, int amount, DateTimeOffset paymentDate, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Payments.FirstOrDefault(p =>
            p.CardNumber == cardNumber &&
            p.Amount == amount &&
            p.PaymentDate == paymentDate));
    }
}