using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace DailyApi.Weather;

internal static class AlertEndpoints
{
    private const string Description = """
        Official alerts for an exact position, in their issuer's own words. Only Madagascar is covered for now.

        - When `alerts` is empty, no alert is in force or announced there, in the feed we read.
        - Alerts come from Météo Madagascar's English feed. An alert published only in French is missing.
        - When `covered` is `false`, `alerts` is `null`: we don't know, so don't show it as "no alert".
        - On a 503, we don't know either. Wait for the number of seconds in the `Retry-After` header.

        Alerts in the requested `language` come first, followed by the others. They are never translated, and are usually in English, so check each alert's `language`. An alert written in several languages appears once in each.

        This is not a warning system: alerts can arrive late or be missing. Always follow the official services.
        """;

    public static void MapAlertEndpoints(this IEndpointRouteBuilder weather) =>
        weather.MapGet("/alerts", GetAlertsAsync)
            .WithName("GetWeatherAlerts")
            .WithSummary("Get the official alerts for a place")
            .WithDescription(Description)
            .AddOpenApiOperationTransformer(PositionQuery.Describe)
            .AddOpenApiOperationTransformer(LanguageQuery.Describe)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<Results<Ok<AlertsResponse>, ValidationProblem, ProblemHttpResult>> GetAlertsAsync(
        [FromQuery, Description(PositionQuery.LatitudeDescription)] string? latitude,
        [FromQuery, Description(PositionQuery.LongitudeDescription)] string? longitude,
        [FromQuery, Description("Language of the alerts to put first: fr or en. Default: fr.")] string? language,
        AlertCache cache,
        IAlertSource source,
        TimeProvider time,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var position = PositionQuery.Read(latitude, longitude, errors);
        var firstLanguage = LanguageQuery.Read(language, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (!source.Covers(position))
        {
            return TypedResults.Ok(new AlertsResponse(
                position.Latitude, position.Longitude, Covered: false, Alerts: null, Source: null, RetrievedAt: null, Stale: false));
        }

        var lookup = await cache.GetAsync(cancellationToken);
        if (lookup.Found is not { } cached)
        {
            return SourceUnavailable.Respond(response, lookup.RetryAfter, "We can't tell whether there are alerts now.");
        }

        var now = time.GetUtcNow();
        var alerts = cached.Value
            .Where(alert => !alert.IsOver(now) && alert.Concerns(position))
            .Select(alert => alert.Alert)
            .OrderByDescending(alert => alert.Language == firstLanguage)
            .ThenBy(alert => alert.Severity);
        return TypedResults.Ok(new AlertsResponse(
            position.Latitude, position.Longitude, Covered: true, [.. alerts], source.Credit, cached.RetrievedAt, cached.IsStale));
    }
}
