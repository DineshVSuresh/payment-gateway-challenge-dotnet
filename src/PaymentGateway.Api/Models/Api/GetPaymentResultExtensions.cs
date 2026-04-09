using Microsoft.AspNetCore.Mvc;

namespace PaymentGateway.Api.Models.Api;

public static class GetPaymentResultExtensions
{
    public static ActionResult ToActionResult(this GetPaymentResult result, ControllerBase controller, Guid id) =>
        result switch
        {
            GetPaymentResult.Found found => controller.Ok(found.Payment),
            GetPaymentResult.NotFound    => controller.Problem(
                title: "Not Found",
                detail: $"No payment with ID {id} was found.",
                statusCode: StatusCodes.Status404NotFound),
            _ => throw new InvalidOperationException($"Unhandled result type: {result.GetType().Name}")
        };
}
