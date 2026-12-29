using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

internal static class WeatherEndpoints
{
    private const string Description = """
        Current conditions, the next 48 hours and the next 7 days, in metric units. Conditions come from weather models, not from a station at the place.

        Every time is an exact moment, written with the place's current UTC offset. After a clock change within the 7 days, such as the start of summer time, the local hour shown is therefore one hour off. For the exact local hour, convert the time with `timeZone`.

        On a 503, wait for the number of seconds in the `Retry-After` header.

        If you use this data, its source requires that you:

        - use it for non-commercial purposes only: a product with ads or subscriptions counts as commercial;
        - show a link next to it, for example `<a href="https://open-meteo.com/">Weather data by Open-Meteo.com</a>`;
        - link to its licence, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), and say if you changed the data.
        """;

    public static IServiceCollection AddWeather(this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<WeatherOptions>, WeatherOptionsValidator>();
        services.AddOptions<WeatherOptions>()
            .BindConfiguration("Weather")
            .ValidateOnStart();
        services.AddHttpClient(nameof(OpenMeteoSource), (provider, client) =>
            client.Timeout = provider.GetRequiredService<IOptions<WeatherOptions>>().Value.Timeout);
        services.AddSingleton<IWeatherSource, OpenMeteoSource>();
        services.AddHttpClient(nameof(OpenMeteoPlaceSource), (provider, client) =>
            client.Timeout = provider.GetRequiredService<IOptions<WeatherOptions>>().Value.Timeout);
        services.AddSingleton<IPlaceSource, OpenMeteoPlaceSource>();
        services.AddHttpClient(nameof(MeteoMadagascarSource), (provider, client) =>
        {
            client.Timeout = provider.GetRequiredService<IOptions<WeatherOptions>>().Value.Timeout;
            client.MaxResponseContentBufferSize = MeteoMadagascarSource.MaxFileSize;
        })
        // A redirect could lead outside the feeds' folders, where nothing says that an alert is official.
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        services.AddSingleton<IAlertSource, MeteoMadagascarSource>();
        services.AddSingleton<AlertCache>();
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
            .AddOpenApiOperationTransformer(PositionQuery.Describe)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        weather.MapPlaceEndpoints();
        weather.MapAlertEndpoints();
    }

    private static async Task<Results<Ok<WeatherResponse>, ValidationProblem, ProblemHttpResult>> GetWeatherAsync(
        [FromQuery, Description(PositionQuery.LatitudeDescription)] string? latitude,
        [FromQuery, Description(PositionQuery.LongitudeDescription)] string? longitude,
        WeatherCache cache,
        IWeatherSource source,
        HttpResponse response,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var position = PositionQuery.Read(latitude, longitude, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var coordinates = new Coordinates(position.Latitude, position.Longitude);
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
}
