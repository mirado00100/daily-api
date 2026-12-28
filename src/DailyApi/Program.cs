using DailyApi;
using DailyApi.Currency;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
{
    document.Info.Title = "Daily API";
    document.Info.Description = "Everyday public data in one place, worldwide, with Madagascar as the default.";
    return Task.CompletedTask;
}));
// Numbers are only ever JSON numbers, so generated clients get a number type and not "number or string".
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict);
builder.Services.AddProxyHeaders();
builder.Services.AddHealthChecks();
builder.Services.AddPerAddressRateLimit();
builder.Services.AddCurrency();

var app = builder.Build();

// First, so that everything after it sees the visitor's address and scheme.
// No HTTPS redirect here: the proxy does it, and a second one could loop.
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

// Only says that the API runs. A source being down must not take the API offline.
app.MapHealthChecks("/health");
app.MapOpenApi();
app.MapScalarApiReference("/docs");

var v1 = app.MapGroup("/v1")
    .RequireRateLimiting(RateLimiting.PolicyName)
    .ProducesProblem(StatusCodes.Status429TooManyRequests);
v1.MapCurrencyEndpoints();

app.Run();
