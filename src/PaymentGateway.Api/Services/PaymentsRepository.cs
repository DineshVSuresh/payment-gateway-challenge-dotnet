using PaymentGateway.Api.Models.Entities;

namespace PaymentGateway.Api.Services;

public class PaymentsRepository : IPaymentsRepository
{
    // The data being stored in memory means that it will be lost when the application restarts. In a real application, this would be replaced with a database or other persistent storage.
    // Also this will have concurrency issues if accessed from multiple threads, but for the sake of this example and simplicity, we will ignore those concerns.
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