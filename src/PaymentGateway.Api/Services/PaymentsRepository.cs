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

    public Payment Get(Guid id)
    {
        return Payments.FirstOrDefault(p => p.Id == id);
    }
}