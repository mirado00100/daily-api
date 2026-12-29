using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DailyApi.Currency;

internal static class CurrencyEndpoints
{
    private const string DefaultBase = "EUR";
    private const string DefaultQuotes = "MGA";
    private const int CodeLength = 3;

    public static IServiceCollection AddCurrency(this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<CurrencyOptions>, CurrencyOptionsValidator>();
        services.AddOptions<CurrencyOptions>()
            .BindConfiguration("Currency")
            .ValidateOnStart();
        services.AddHttpClient(nameof(FrankfurterSource), (provider, client) =>
            client.Timeout = provider.GetRequiredService<IOptions<CurrencyOptions>>().Value.Timeout);
        services.AddSingleton<ICurrencySource, FrankfurterSource>();
        services.AddSingleton<CurrencyRateCache>();
        return services;
    }

    public static void MapCurrencyEndpoints(this IEndpointRouteBuilder routes) =>
        routes.MapGroup("/currency").WithTags("Currency")
            .MapGet("/rates", GetRatesAsync)
            .WithName("GetCurrencyRates")
            .WithSummary("Get exchange rates")
            .WithDescription("Reference rates for information, not for trading. Rates come from the source named in the response.")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<Results<Ok<CurrencyRatesResponse>, ValidationProblem, ProblemHttpResult>> GetRatesAsync(
        [FromQuery(Name = "base"), Description("Three-letter code of the currency to convert from. Default: EUR.")] string? baseCode,
        [FromQuery, Description("Codes of the currencies to convert to, separated by commas. Default: MGA.")] string? quotes,
        CurrencyRateCache cache,
        ICurrencySource source,
        CancellationToken cancellationToken)
    {
        var from = Normalize(string.IsNullOrWhiteSpace(baseCode) ? DefaultBase : baseCode);
        var to = (string.IsNullOrWhiteSpace(quotes) ? DefaultQuotes : quotes)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (FindProblem(from, to, IsWellFormed, "is not a three-letter currency code") is { } malformed)
        {
            return malformed;
        }

        var cached = await cache.GetAsync(cancellationToken);
        if (cached is null)
        {
            return TypedResults.Problem(
                "The exchange rate source can't be reached. Try again in a few minutes.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (FindProblem(from, to, cached.Table.Contains, "is not a known currency") is { } unknown)
        {
            return unknown;
        }

        return TypedResults.Ok(new CurrencyRatesResponse(
            from,
            [.. to.Select(code => cached.Table.Convert(from, code))],
            source.Credit,
            cached.RetrievedAt,
            cached.IsStale));
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();

    private static bool IsWellFormed(string code) => code.Length == CodeLength && code.All(char.IsAsciiLetterUpper);

    private static ValidationProblem? FindProblem(string from, List<string> to, Predicate<string> isValid, string reason)
    {
        var errors = new Dictionary<string, string[]>();
        if (!isValid(from))
        {
            errors["base"] = [$"'{from}' {reason}."];
        }

        if (to.Count == 0)
        {
            errors["quotes"] = ["Give at least one currency code."];
        }
        else if (to.Where(code => !isValid(code)).ToList() is { Count: > 0 } invalid)
        {
            errors["quotes"] = [.. invalid.Select(code => $"'{code}' {reason}.")];
        }

        return errors.Count == 0 ? null : TypedResults.ValidationProblem(errors);
    }
}
