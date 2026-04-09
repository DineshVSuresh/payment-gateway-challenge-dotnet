using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Models.Entities;

namespace PaymentGateway.Api.Services
{
    public interface IPaymentsRepository
    {
        void Add(Payment payment);

        Payment Get(Guid id);
    }
}
