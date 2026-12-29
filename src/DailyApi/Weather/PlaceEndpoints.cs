using System.ComponentModel;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DailyApi.Weather;

internal static class PlaceEndpoints
{
    private const int MinNameLength = 2;
    private const int MaxNameLength = 100;
    private const string DefaultLanguage = "fr";

    private static readonly string[] Languages = [DefaultLanguage, "en"];

    private const string Description = """
        Finds places by name, with the coordinates to ask for their weather. Two letters match a whole name, and three or more match the beginning of one. Add a country or region after a comma to narrow the search, such as `Paris, Texas`.

        Write the name in the chosen language: `Londres` finds London first with `language=fr`, but not with `language=en`.

        When searching while a person types, wait for a pause in typing: each different text is a new request.

        On a 503, wait for the number of seconds in the `Retry-After` header.

        If you use this data, its sources require that you:

        - use it for non-commercial purposes only: a product with ads or subscriptions counts as commercial;
        - show a link to both next to it, for example `<a href="https://open-meteo.com/">Open-Meteo.com</a>` and `<a href="https://www.geonames.org/">GeoNames</a>`;
        - link to their licence, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), and say if you changed the data.
        """;

    public static void MapPlaceEndpoints(this IEndpointRouteBuilder weather) =>
        weather.MapGet("/places", GetPlacesAsync)
            .WithName("GetWeatherPlaces")
            .WithSummary("Find a place by name")
            .WithDescription(Description)
            .AddOpenApiOperationTransformer(DescribeParameters)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<Results<Ok<PlacesResponse>, ValidationProblem, ProblemHttpResult>> GetPlacesAsync(
        [FromQuery, Description("Name or postal code to look for, from 2 to 100 characters.")] string? name,
        [FromQuery, Description("Language the name is written in, and of the names returned when known: fr or en. Default: fr.")] string? language,
        PlaceCache cache,
        IPlaceSource source,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var search = new PlaceSearch(ReadName(name, errors), ReadLanguage(language, errors));
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var lookup = await cache.GetAsync(search, cancellationToken);
        return lookup.Found is { } cached
            ? TypedResults.Ok(new PlacesResponse(cached.Value, source.Credits, cached.RetrievedAt, cached.IsStale))
            : SourceUnavailable.Respond(response, lookup.RetryAfter, "Places can't be searched now.");
    }

    private static string ReadName(string? text, Dictionary<string, string[]> errors)
    {
        var name = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (name.Length is < MinNameLength or > MaxNameLength)
        {
            errors["name"] = [$"Give a name of {MinNameLength} to {MaxNameLength} characters."];
        }

        return name;
    }

    private static string ReadLanguage(string? text, Dictionary<string, string[]> errors)
    {
        var language = string.IsNullOrWhiteSpace(text) ? DefaultLanguage : text.Trim().ToLowerInvariant();
        if (!Languages.Contains(language, StringComparer.Ordinal))
        {
            errors["language"] = [$"'{language}' is not available. Use {string.Join(" or ", Languages)}."];
        }

        return language;
    }

    /// <summary>Both are read as optional text to explain what is wrong with them, but clients must see the limits and choices.</summary>
    private static Task DescribeParameters(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            switch (parameter.Name)
            {
                case "name":
                    parameter.Required = true;
                    parameter.Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = MinNameLength, MaxLength = MaxNameLength };
                    break;
                case "language":
                    parameter.Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String,
                        Enum = [.. Languages.Select(language => (JsonNode)language)],
                        Default = DefaultLanguage,
                    };
                    break;
            }
        }

        return Task.CompletedTask;
    }
}
