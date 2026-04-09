using PaymentGateway.Api.Models.Api;
using PaymentGateway.Api.Models.Entities;

namespace PaymentGateway.Api.Services
{
    public interface IPaymentsRepository
    {
        void Add(Payment payment);

        Task<Payment?> GetAsync(Guid id, CancellationToken cancellationToken = default);

        Task<Payment?> FindDuplicateAsync(string cardNumber, int amount, DateTimeOffset paymentDate, CancellationToken cancellationToken = default);
    }
}
