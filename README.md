# Payment Gateway

A RESTful API that allows merchants to process card payments and retrieve payment details. The gateway validates requests, forwards payments to an acquiring bank, and stores the results.

## Getting Started

### Prerequisites
- .NET 8 SDK
- Docker (for the bank simulator)

### Running the Bank Simulator
```bash
docker-compose up
```

### Running the API
```bash
dotnet run --project src/PaymentGateway.Api
```

The API will be available at `https://localhost:5001` (or `http://localhost:5000`). Swagger UI is available in development mode at `/swagger`.

### Running Tests
```bash
dotnet test
```

## Project Structure
```
src/
    PaymentGateway.Api          - ASP.NET Core Web API
test/
    PaymentGateway.Api.Tests          - Integration tests
    PaymentGateway.Api.UnitTests      - Unit tests
    PaymentGateway.Api.ContractTests  - Contract tests (WireMock)
imposters/                            - Bank simulator configuration
```

## API Endpoints

### POST /api/payments
Process a new card payment.

**Headers:**
- `X-Api-Key` (required): API key configured in `appsettings.json`

**Request body:**
```json
{
  "cardNumber": "2222405343248877",
  "expiryMonth": 4,
  "expiryYear": 2027,
  "currency": "GBP",
  "amount": 100,
  "cvv": "123",
  "paymentDate": "2026-04-09T12:00:00Z"
}
```

**Responses:**
- `200 OK` with payment details (status: `Authorized` or `Declined`)
- `422 Unprocessable Entity` with `paymentStatus: "Rejected"` when validation fails
- `502 Bad Gateway` when the bank is unavailable
- `504 Gateway Timeout` when the bank does not respond in time

### GET /api/payments/{id}
Retrieve a previously made payment by its ID.

**Headers:**
- `X-Api-Key` (required)

**Responses:**
- `200 OK` with payment details
- `404 Not Found`
- `400 Bad Request` if the ID is not a valid GUID

## Key Design Decisions

### Architecture
- **Controller -> Handler -> Repository/BankClient**: The controller is kept thin, delegating business logic to `PaymentsHandler`. This separation makes the handler independently testable without HTTP concerns.
- **Result types (`CreatePaymentResult`, `GetPaymentResult`)**: Discriminated union-style records are used instead of exceptions for control flow. This makes all possible outcomes explicit and forces the caller to handle each case.
- **Extension methods for mapping results to HTTP responses (`ToActionResult`)**: Keeps the controller clean and centralises HTTP status code decisions.

### Validation
- FluentValidation with auto-validation is used so that invalid requests are rejected before reaching the handler, ensuring the bank is never called with bad data.
- Validation rules cover all required fields: card number (14-19 digits, numeric only), expiry month/year (must be in the future), currency (USD, GBP, EUR), amount (positive integer), and CVV (3-4 digits, numeric only).

### Security
- API key authentication via the `X-Api-Key` header, implemented as a custom `AuthenticationHandler` to integrate with ASP.NET's authorization pipeline (`[Authorize]`, `[AllowAnonymous]`).
- Full card numbers are never returned in API responses. The `ToResponse` method masks the card number to the last four digits before it leaves the handler.

### Bank Client Resilience
- Retry with exponential backoff and jitter for transient failures (5xx responses, `HttpRequestException`).
- Circuit breaker to stop hammering the bank when it is down, allowing it time to recover.
- Configurable timeout per request.
- All resilience settings are configured via `appsettings.json` under `BankSimulator:Retry`.

### Idempotency
- A basic duplicate detection check prevents the same payment (same card number, amount, and payment date) from being processed twice. If a duplicate is detected, the existing payment is returned without calling the bank again.

### Error Handling
- `ExceptionHandlingMiddleware` catches unhandled exceptions and returns a consistent `ProblemDetails` response, preventing stack traces from leaking to clients.
- `RequestLoggingMiddleware` logs every request/response for observability.

## Test Strategy

| Project | Type | What it covers |
|---|---|---|
| `PaymentGateway.Api.UnitTests` | Unit | Handler logic, repository, validator rules, authentication handler |
| `PaymentGateway.Api.Tests` | Integration | Full HTTP pipeline (controller, validation, serialization, auth) |
| `PaymentGateway.Api.ContractTests` | Contract | BankClient request/response shape using WireMock, ensuring the gateway and bank simulator agree on the API contract |

## Future Enhancements

- **Database storage**: The current `PaymentsRepository` uses an in-memory `List<Payment>` as a test double. In a production system, this should be replaced with a persistent database (e.g., PostgreSQL, SQL Server) behind the `IPaymentsRepository` interface. The interface is already in place, so this change would only require a new implementation and updated DI registration — no changes to the handler or controller.
- **Merchant identification**: Associate payments with specific merchants and scope API keys per merchant.
- **Structured logging sink**: The application uses structured logging throughout, but currently writes to the console. A production deployment would benefit from a sink like Seq, Datadog, or Application Insights.
