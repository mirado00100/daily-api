using System.ComponentModel;
using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace DailyApi.Weather;

internal static class WeatherEndpoints
{
    private const double MaxLatitude = 90;
    private const double MaxLongitude = 180;

    private const string Description = """
        Current conditions, the next 48 hours and the next 7 days, in metric units. Conditions come from weather models, not from a station at the place.

        Every time is an exact moment, written with the place's current UTC offset. After a clock change within the 7 days, such as the start of summer time, the local hour shown is therefore one hour off. For the exact local hour, convert the time with `timeZone`.

        On a 503, wait for the number of seconds in the `Retry-After` header.

        If you use this data, its source requires that you:

        - use it for non-commercial purposes only: a product with ads or subscriptions counts as commercial;
        - show a link next to it, for example `<a href="https://open-meteo.com/">Weather data by Open-Meteo.com</a>`;
        - link to its licence, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), and say if you changed the data.
        """;

    private static readonly Coordinates Antananarivo = new(-18.91, 47.54);

    public static IServiceCollection AddWeather(this IServiceCollection services)
    {
        services.AddOptions<WeatherOptions>()
            .BindConfiguration("Weather")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient(nameof(OpenMeteoSource), (provider, client) =>
            client.Timeout = provider.GetRequiredService<IOptions<WeatherOptions>>().Value.Timeout);
        services.AddSingleton<IWeatherSource, OpenMeteoSource>();
        services.AddHttpClient(nameof(OpenMeteoPlaceSource), (provider, client) =>
            client.Timeout = provider.GetRequiredService<IOptions<WeatherOptions>>().Value.Timeout);
        services.AddSingleton<IPlaceSource, OpenMeteoPlaceSource>();
        services.AddSingleton<SourceQuota>();
        services.AddSingleton<PlaceCache>();
        services.AddSingleton<WeatherCache>();
        return services;
    }

    public static void MapWeatherEndpoints(this IEndpointRouteBuilder routes)
    {
        var weather = routes.MapGroup("/weather").WithTags("Weather");
        weather.MapGet("", GetWeatherAsync)
            .WithName("GetWeather")
            .WithSummary("Get the weather of a place")
            .WithDescription(Description)
            .AddOpenApiOperationTransformer(DescribeCoordinatesAsNumbers)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        weather.MapPlaceEndpoints();
    }

    private static async Task<Results<Ok<WeatherResponse>, ValidationProblem, ProblemHttpResult>> GetWeatherAsync(
        [FromQuery, Description("Latitude in decimal degrees, from -90 to 90. Give both coordinates, or neither for Antananarivo.")] string? latitude,
        [FromQuery, Description("Longitude in decimal degrees, from -180 to 180. Give both coordinates, or neither for Antananarivo.")] string? longitude,
        WeatherCache cache,
        IWeatherSource source,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var coordinates = ReadCoordinates(latitude, longitude, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var lookup = await cache.GetAsync(coordinates, cancellationToken);
        if (lookup.Found is not { } cached)
        {
            return SourceUnavailable.Respond(response, lookup.RetryAfter, "The weather of this place can't be retrieved now.");
        }

        return TypedResults.Ok(new WeatherResponse(
            coordinates.Latitude,
            coordinates.Longitude,
            cached.Value.TimeZone,
            cached.Value.Current,
            cached.Value.Hourly,
            cached.Value.Daily,
            source.Credit,
            cached.RetrievedAt,
            cached.IsStale));
    }

    /// <summary>They are read as text to explain what is wrong with them, but clients must see numbers.</summary>
    private static Task DescribeCoordinatesAsNumbers(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            var max = parameter.Name == "latitude" ? MaxLatitude : MaxLongitude;
            parameter.Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.Number,
                Format = "double",
                Minimum = (-max).ToString(CultureInfo.InvariantCulture),
                Maximum = max.ToString(CultureInfo.InvariantCulture),
            };
        }

        return Task.CompletedTask;
    }

    private static Coordinates ReadCoordinates(string? latitude, string? longitude, Dictionary<string, string[]> errors) =>
        string.IsNullOrWhiteSpace(latitude) && string.IsNullOrWhiteSpace(longitude)
            ? Antananarivo
            : new Coordinates(
                ReadDegrees(latitude, "latitude", MaxLatitude, errors),
                ReadDegrees(longitude, "longitude", MaxLongitude, errors));

    private static double ReadDegrees(string? text, string parameter, double max, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            errors[parameter] = ["Give both latitude and longitude, or neither."];
            return 0;
        }

        // The comparison also refuses NaN, which is neither above nor below anything.
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees) && degrees >= -max && degrees <= max)
        {
            return degrees;
        }

        errors[parameter] = [string.Create(CultureInfo.InvariantCulture, $"'{text}' is not a number from {-max} to {max}, such as 47.54.")];
        return 0;
    }
}
