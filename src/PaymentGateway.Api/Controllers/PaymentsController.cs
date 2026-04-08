using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PaymentsController : Controller
{
    private readonly PaymentsRepository _paymentsRepository;
    private readonly IPaymentsHandler _paymentsHandler;

    public PaymentsController(PaymentsRepository paymentsRepository, IPaymentsHandler paymentsHandler)
    {
        _paymentsRepository = paymentsRepository;
        _paymentsHandler = paymentsHandler;
    }

    [HttpPost]
    public async Task<ActionResult<PostPaymentResponse?>> CreatePaymentAsync([FromBody] PostPaymentRequest paymentsRequest)
    {
        var payment = await _paymentsHandler.CreatePaymentAsync(paymentsRequest);

        if (payment is null)
        {
            return new NotFoundResult();
        }

        return new OkObjectResult(payment);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PostPaymentResponse?>> GetPaymentAsync(Guid id)
    {
        var payment = _paymentsRepository.Get(id);

        if(payment is null)
        {
            return new NotFoundResult();
        }

        return new OkObjectResult(payment);
    }
}