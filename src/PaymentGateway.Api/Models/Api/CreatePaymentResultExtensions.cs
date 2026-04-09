using Microsoft.AspNetCore.Mvc;

namespace PaymentGateway.Api.Models.Api;

public static class CreatePaymentResultExtensions
{
    public static ActionResult ToActionResult(this CreatePaymentResult result, ControllerBase controller) =>
        result switch
        {
            CreatePaymentResult.Success success => controller.Ok(success.Payment),
            CreatePaymentResult.BankTimedOut    => controller.Problem(
                title: "Gateway Timeout",
                detail: "The bank did not respond in time.",
                statusCode: StatusCodes.Status504GatewayTimeout),
            CreatePaymentResult.BankUnavailable => controller.Problem(
                title: "Bad Gateway",
                detail: "The bank is currently unavailable.",
                statusCode: StatusCodes.Status502BadGateway),
            _ => throw new InvalidOperationException($"Unhandled result type: {result.GetType().Name}")
        };
}
