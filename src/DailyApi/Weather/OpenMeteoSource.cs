using System.Globalization;
using System.Text.Json.Serialization;

namespace DailyApi.Weather;

/// <summary>Forecasts from https://open-meteo.com. See docs/adr/0005.</summary>
internal sealed class OpenMeteoSource(IHttpClientFactory clients) : IWeatherSource
{
    // Unix times are exact, whatever the place's clock changes. Two more hours than we return: see ReadHours.
    private const string ForecastUrl = "https://api.open-meteo.com/v1/forecast"
        + "?timezone=auto&timeformat=unixtime&forecast_hours=50&forecast_days=7"
        + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,wind_direction_10m,weather_code,is_day"
        + "&hourly=temperature_2m,weather_code,precipitation_probability,precipitation,wind_speed_10m,wind_direction_10m"
        + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum,precipitation_probability_max,sunrise,sunset";

    private const int HoursReturned = 48;
    private const long SecondsInAnHour = 60 * 60;
    private const long SecondsInADay = 24 * SecondsInAnHour;

    // Lower codes are for clouds and fog.
    private const int FirstPrecipitationCode = 51;

    public WeatherSourceCredit Credit { get; } =
        OpenMeteo.CreditFor("Fields renamed and regrouped, and weather codes replaced with condition names.");

    public async Task<WeatherForecast> GetForecastAsync(Coordinates coordinates, CancellationToken cancellationToken)
    {
        try
        {
            using var client = clients.CreateClient(nameof(OpenMeteoSource));
            var uri = new Uri(string.Create(
                CultureInfo.InvariantCulture,
                $"{ForecastUrl}&latitude={coordinates.Latitude}&longitude={coordinates.Longitude}"));
            var answer = await client.GetFromJsonAsync<Answer>(uri, cancellationToken);
            return ReadForecast(answer);
        }
        // Whatever goes wrong with an outside response is the source's failure, except our caller cancelling.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new WeatherSourceException("Open-Meteo gave no usable forecast.", SourceFailures.Classify(exception), exception);
        }
    }

    private static WeatherForecast ReadForecast(Answer? answer)
    {
        if (answer is not { TimeZone: { } timeZone, UtcOffsetSeconds: { } seconds, Current: { Time: { } now } current, Hourly: { } hourly, Daily: { } daily })
        {
            throw new InvalidDataException("A section of the forecast is missing.");
        }

        var offset = TimeSpan.FromSeconds(seconds);
        return new WeatherForecast(
            timeZone,
            new CurrentWeather(
                ToLocal(now, offset),
                current.Temperature,
                current.ApparentTemperature,
                current.Humidity,
                current.WindSpeed,
                current.WindDirection,
                ToCondition(current.WeatherCode),
                current.IsDay is { } isDay ? isDay == 1 : null),
            ReadHours(hourly, now, offset),
            ReadDays(daily, offset));
    }

    /// <summary>
    /// Open-Meteo gives rain, and the condition that goes with it, for the hour before each time: they come from the next row.
    /// Clouds and fog are for the exact time, like the temperature.
    /// It can also start with an hour that is over, where the time zone isn't a whole number of hours.
    /// </summary>
    private static List<HourlyWeather> ReadHours(HourlyColumns columns, long now, TimeSpan offset)
    {
        var times = RequireRows(columns.Time);
        var temperatures = RequireSameLength(columns.Temperature, times);
        var codes = RequireSameLength(columns.WeatherCode, times);
        var chances = RequireSameLength(columns.PrecipitationProbability, times);
        var amounts = RequireSameLength(columns.Precipitation, times);
        var windSpeeds = RequireSameLength(columns.WindSpeed, times);
        var windDirections = RequireSameLength(columns.WindDirection, times);
        return [.. Enumerable.Range(0, times.Count - 1)
            .Where(i => times[i] + SecondsInAnHour > now)
            .Take(HoursReturned)
            .Select(i => new HourlyWeather(
                ToLocal(times[i], offset),
                temperatures[i],
                ToCondition(ChooseCode(codes[i], codes[i + 1])),
                chances[i + 1],
                amounts[i + 1],
                windSpeeds[i],
                windDirections[i]))];
    }

    /// <summary>When the hour is dry but the one before it wasn't, the next row is the closest known sky.</summary>
    private static int? ChooseCode(int? atStart, int? next) =>
        next is null or >= FirstPrecipitationCode || atStart is null or >= FirstPrecipitationCode ? next : atStart;

    private static List<DailyWeather> ReadDays(DailyColumns columns, TimeSpan offset)
    {
        var times = RequireRows(columns.Time);
        var minimums = RequireSameLength(columns.MinTemperature, times);
        var maximums = RequireSameLength(columns.MaxTemperature, times);
        var codes = RequireSameLength(columns.WeatherCode, times);
        var chances = RequireSameLength(columns.PrecipitationProbability, times);
        var amounts = RequireSameLength(columns.Precipitation, times);
        var sunrises = RequireSameLength(columns.Sunrise, times);
        var sunsets = RequireSameLength(columns.Sunset, times);
        return [.. times.Select((time, i) =>
        {
            var hasSunriseAndSunset = HasSunriseAndSunset(sunrises[i], sunsets[i]);
            return new DailyWeather(
                DateOnly.FromDateTime(ToLocal(time, offset).DateTime),
                minimums[i],
                maximums[i],
                ToCondition(codes[i]),
                chances[i],
                amounts[i],
                hasSunriseAndSunset ? ToLocal(sunrises[i]!.Value, offset) : null,
                hasSunriseAndSunset ? ToLocal(sunsets[i]!.Value, offset) : null);
        })];
    }

    /// <summary>Near the poles, Open-Meteo sends the same time twice when the sun stays down, and 24 hours when it stays up.</summary>
    private static bool HasSunriseAndSunset(long? sunrise, long? sunset) =>
        sunset - sunrise is > 0 and < SecondsInADay;

    private static List<long> RequireRows(List<long>? times) =>
        times is { Count: > 0 } ? times : throw new InvalidDataException("The forecast has no times.");

    private static List<T> RequireSameLength<T>(List<T>? column, List<long> times) =>
        column?.Count == times.Count ? column : throw new InvalidDataException("A column of the forecast is missing or incomplete.");

    /// <summary>Open-Meteo gives one offset for the whole forecast, so local times don't follow a clock change within it. See docs/adr/0005.</summary>
    private static DateTimeOffset ToLocal(long unixSeconds, TimeSpan offset) =>
        DateTimeOffset.FromUnixTimeSeconds(unixSeconds).ToOffset(offset);

    /// <summary>Reads the World Meteorological Organization codes that Open-Meteo uses.</summary>
    private static WeatherCondition ToCondition(int? code) => code switch
    {
        0 => WeatherCondition.Clear,
        1 => WeatherCondition.MostlyClear,
        2 => WeatherCondition.PartlyCloudy,
        3 => WeatherCondition.Overcast,
        45 => WeatherCondition.Fog,
        48 => WeatherCondition.FreezingFog,
        51 => WeatherCondition.LightDrizzle,
        53 => WeatherCondition.Drizzle,
        55 => WeatherCondition.HeavyDrizzle,
        56 => WeatherCondition.LightFreezingDrizzle,
        57 => WeatherCondition.FreezingDrizzle,
        61 => WeatherCondition.LightRain,
        63 => WeatherCondition.Rain,
        65 => WeatherCondition.HeavyRain,
        66 => WeatherCondition.LightFreezingRain,
        67 => WeatherCondition.FreezingRain,
        71 => WeatherCondition.LightSnow,
        73 => WeatherCondition.Snow,
        75 => WeatherCondition.HeavySnow,
        77 => WeatherCondition.SnowGrains,
        80 => WeatherCondition.LightShowers,
        81 => WeatherCondition.Showers,
        82 => WeatherCondition.HeavyShowers,
        85 => WeatherCondition.LightSnowShowers,
        86 => WeatherCondition.HeavySnowShowers,
        95 => WeatherCondition.Thunderstorm,
        96 => WeatherCondition.ThunderstormHail,
        99 => WeatherCondition.ThunderstormHeavyHail,
        _ => WeatherCondition.Unknown,
    };

    private sealed record Answer(
        [property: JsonPropertyName("timezone")] string? TimeZone,
        [property: JsonPropertyName("utc_offset_seconds")] int? UtcOffsetSeconds,
        CurrentValues? Current,
        HourlyColumns? Hourly,
        DailyColumns? Daily);

    private sealed record CurrentValues(
        long? Time,
        [property: JsonPropertyName("temperature_2m")] double? Temperature,
        [property: JsonPropertyName("apparent_temperature")] double? ApparentTemperature,
        [property: JsonPropertyName("relative_humidity_2m")] double? Humidity,
        [property: JsonPropertyName("wind_speed_10m")] double? WindSpeed,
        [property: JsonPropertyName("wind_direction_10m")] double? WindDirection,
        [property: JsonPropertyName("weather_code")] int? WeatherCode,
        [property: JsonPropertyName("is_day")] int? IsDay);

    private sealed record HourlyColumns(
        List<long>? Time,
        [property: JsonPropertyName("temperature_2m")] List<double?>? Temperature,
        [property: JsonPropertyName("weather_code")] List<int?>? WeatherCode,
        [property: JsonPropertyName("precipitation_probability")] List<double?>? PrecipitationProbability,
        List<double?>? Precipitation,
        [property: JsonPropertyName("wind_speed_10m")] List<double?>? WindSpeed,
        [property: JsonPropertyName("wind_direction_10m")] List<double?>? WindDirection);

    private sealed record DailyColumns(
        List<long>? Time,
        [property: JsonPropertyName("weather_code")] List<int?>? WeatherCode,
        [property: JsonPropertyName("temperature_2m_max")] List<double?>? MaxTemperature,
        [property: JsonPropertyName("temperature_2m_min")] List<double?>? MinTemperature,
        [property: JsonPropertyName("precipitation_sum")] List<double?>? Precipitation,
        [property: JsonPropertyName("precipitation_probability_max")] List<double?>? PrecipitationProbability,
        List<long?>? Sunrise,
        List<long?>? Sunset);
}
