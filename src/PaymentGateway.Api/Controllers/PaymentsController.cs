using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Models.Api;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentsHandler _paymentsHandler;

    public PaymentsController(IPaymentsHandler paymentsHandler)
    {
        _paymentsHandler = paymentsHandler;
    }

    [HttpPost]
    public async Task<ActionResult<PaymentResponse>> CreatePaymentAsync([FromBody] PaymentRequest paymentsRequest, CancellationToken cancellationToken)
    {
        var payment = await _paymentsHandler.CreatePaymentAsync(paymentsRequest, cancellationToken);

        if (payment is null)
            return StatusCode(StatusCodes.Status502BadGateway, "Payment could not be processed. The bank is unavailable.");

        return Ok(payment);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PaymentResponse>> GetPaymentAsync(Guid id, CancellationToken cancellationToken)
    {
        var payment = await _paymentsHandler.GetPaymentAsync(id, cancellationToken);
        return payment is null ? NotFound() : Ok(payment);
    }
}
