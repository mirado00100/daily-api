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
builder.Services.AddPerAddressRateLimit();
builder.Services.AddCurrency();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();

app.MapOpenApi();
app.MapScalarApiReference("/docs");

var v1 = app.MapGroup("/v1")
    .RequireRateLimiting(RateLimiting.PolicyName)
    .ProducesProblem(StatusCodes.Status429TooManyRequests);
v1.MapCurrencyEndpoints();

app.Run();
