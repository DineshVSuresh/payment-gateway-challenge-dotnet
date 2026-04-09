using System.Net;
using System.Text.Encodings.Web;

using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using PaymentGateway.Api.Authentication;

namespace PaymentGateway.Api.UnitTests.Authentication;

public class ApiKeyAuthenticationHandlerTests
{
    private const string ValidApiKey = "test-api-key";

    private static HttpClient BuildTestClient(string? configuredApiKey = ValidApiKey)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configuredApiKey is not null
                ? new Dictionary<string, string?> { ["ApiKey"] = configuredApiKey }
                : [])
            .Build();

        var builder = new WebHostBuilder()
            .Configure(app =>
            {
                app.UseAuthentication();
                app.Run(async context =>
                {
                    var authResult = await context.AuthenticateAsync(ApiKeyAuthenticationHandler.SchemeName);
                    if (!authResult.Succeeded)
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return;
                    }

                    context.Response.StatusCode = StatusCodes.Status200OK;
                });
            })
            .ConfigureServices(services =>
            {
                services.AddSingleton<IConfiguration>(config);
                services.AddAuthentication(ApiKeyAuthenticationHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
                        ApiKeyAuthenticationHandler.SchemeName, null);
            });

        var server = new TestServer(builder);
        return server.CreateClient();
    }

    [Fact]
    public async Task ReturnsSuccess_WhenApiKeyIsValid()
    {
        var client = BuildTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ValidApiKey);

        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Returns401_WhenApiKeyHeaderIsMissing()
    {
        var client = BuildTestClient();

        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Returns401_WhenApiKeyIsInvalid()
    {
        var client = BuildTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "wrong-key");

        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Returns401_WhenApiKeyIsEmpty()
    {
        var client = BuildTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "");

        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Returns401_WhenServerApiKeyIsNotConfigured()
    {
        var client = BuildTestClient(configuredApiKey: null);
        client.DefaultRequestHeaders.Add("X-Api-Key", ValidApiKey);

        var response = await client.GetAsync("/");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
