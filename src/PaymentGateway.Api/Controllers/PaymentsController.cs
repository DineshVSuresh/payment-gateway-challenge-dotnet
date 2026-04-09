using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Models.Api;

namespace PaymentGateway.Api.Controllers;

[Route("api/payments")]
[ApiController]
[Authorize]
public class PaymentsController : ControllerBase
{
    private readonly IPaymentsHandler _paymentsHandler;

    public PaymentsController(IPaymentsHandler paymentsHandler)
    {
        _paymentsHandler = paymentsHandler;
    }

    [HttpPost(Name = "CreatePayment")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<PaymentResponse>> CreatePaymentAsync(PaymentRequest paymentsRequest, CancellationToken cancellationToken)
    {
        var result = await _paymentsHandler.CreatePaymentAsync(paymentsRequest, cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("{id}", Name = "GetPayment")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> GetPaymentAsync(string id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var paymentId))
        {
            return Problem(
                title: "Bad Request",
                detail: $"'{id}' is not a valid payment ID.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await _paymentsHandler.GetPaymentAsync(paymentId, cancellationToken);

        return result.ToActionResult(this, paymentId);
    }
}
