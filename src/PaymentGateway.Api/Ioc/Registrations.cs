using PaymentGateway.Api.Handlers;
using PaymentGateway.Api.Services;

namespace PaymentGateway.Api.Ioc;

public static class Registrations
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddSingleton<PaymentsRepository>();
        services.AddSingleton<IPaymentsHandler, PaymentsHandler>();

        services.AddHttpClient<IBankClient, BankClient>(client =>
        {
            client.BaseAddress = new Uri(configuration["BankSimulator:BaseUrl"]!);
        });

        return services;
    }
}
