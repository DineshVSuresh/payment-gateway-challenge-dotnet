using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.OpenApi.Models;
using Polly;
using PaymentGateway.Api.Authentication;
using PaymentGateway.Api.Config;
using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Validators;

namespace PaymentGateway.Api.Ioc;

public static class Registrations
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILogger<PaymentsController>>();

                    var errors = context.ModelState
                        .Where(e => e.Value?.Errors.Count > 0)
                        .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage));

                    logger.LogWarning("Payment request validation failed: {Errors}", errors);

                    var problemDetails = new ValidationProblemDetails(context.ModelState)
                    {
                        Status = StatusCodes.Status422UnprocessableEntity,
                    };
                    problemDetails.Extensions["paymentStatus"] = Models.PaymentStatus.Rejected;

                    return new UnprocessableEntityObjectResult(problemDetails);
                };
            });

        services.AddFluentValidationAutoValidation();
        services.AddValidatorsFromAssemblyContaining<PaymentRequestValidator>();

        services.AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
                ApiKeyAuthenticationHandler.SchemeName, null);

        services.AddAuthorization();

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.AddSecurityDefinition(ApiKeyAuthenticationHandler.SchemeName, new OpenApiSecurityScheme
            {
                Name = ApiKeyAuthenticationHandler.HeaderName,
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Description = "Enter your API key"
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = ApiKeyAuthenticationHandler.SchemeName
                        }
                    },
                    Array.Empty<string>()
                }
            });
        });
        services.AddSingleton<IPaymentsRepository, PaymentsRepository>();
        services.AddScoped<IPaymentsHandler, PaymentsHandler>();

        var bankOptions = configuration
            .GetSection(BankSimulatorOptions.SectionName)
            .Get<BankSimulatorOptions>()!;

        services.AddHttpClient<IBankClient, BankClient>(client =>
        {
            client.BaseAddress = new Uri(bankOptions.BaseUrl);
        })
        .AddResilienceHandler("bank-pipeline", (builder, context) =>
        {
            var logger = context.ServiceProvider.GetRequiredService<ILogger<BankClient>>();

            builder.AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = bankOptions.Retry.MaxAttempts,
                Delay = TimeSpan.FromMilliseconds(bankOptions.Retry.DelayMilliseconds),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .HandleResult(r => (int)r.StatusCode >= 500),
                OnRetry = args =>
                {
                    logger.LogWarning(
                        "Retrying bank request. Attempt {Attempt}/{MaxAttempts}, delay {Delay}ms. Reason: {Reason}",
                        args.AttemptNumber + 1,
                        bankOptions.Retry.MaxAttempts,
                        args.RetryDelay.TotalMilliseconds,
                        args.Outcome.Exception?.Message ?? args.Outcome.Result?.StatusCode.ToString());
                    return ValueTask.CompletedTask;
                }
            });

            builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                SamplingDuration = TimeSpan.FromSeconds(60),
                FailureRatio = 0.5,
                MinimumThroughput = 5,
                BreakDuration = TimeSpan.FromSeconds(30),
                OnOpened = args =>
                {
                    logger.LogError(
                        "Circuit breaker opened — bank is unavailable. Breaking for {BreakDuration}s",
                        args.BreakDuration.TotalSeconds);
                    return ValueTask.CompletedTask;
                },
                OnClosed = args =>
                {
                    logger.LogInformation("Circuit breaker closed — bank connectivity restored");
                    return ValueTask.CompletedTask;
                },
                OnHalfOpened = args =>
                {
                    logger.LogInformation("Circuit breaker half-open — probing bank connectivity");
                    return ValueTask.CompletedTask;
                }
            });

            builder.AddTimeout(TimeSpan.FromSeconds(bankOptions.Retry.TimeoutSeconds));
        });

        return services;
    }
}
