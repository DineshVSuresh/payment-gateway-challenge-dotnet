using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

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
    public async Task<ActionResult<PostPaymentResponse>> CreatePaymentAsync([FromBody] PaymentRequest paymentsRequest)
    {
        var payment = await _paymentsHandler.CreatePaymentAsync(paymentsRequest);

        if (payment is null)
            return StatusCode(StatusCodes.Status502BadGateway, "Payment could not be processed. The bank is unavailable.");

        return Ok(payment);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PostPaymentResponse>> GetPaymentAsync(Guid id)
    {
        var payment = await _paymentsHandler.GetPaymentAsync(id);
        return payment is null ? NotFound() : Ok(payment);
    }
}
