using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

namespace PaymentGateway.Api.Handlers;

public interface IPaymentsHandler
{
    Task<PostPaymentResponse?> CreatePaymentAsync(PostPaymentRequest request);
}
