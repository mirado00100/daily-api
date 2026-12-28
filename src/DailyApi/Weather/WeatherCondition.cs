using System.Text.Json;
using System.Text.Json.Serialization;

namespace DailyApi.Weather;

/// <summary>Our own conditions, so that changing the source never changes them. Sent as "light-rain".</summary>
[JsonConverter(typeof(WeatherConditionConverter))]
internal enum WeatherCondition
{
    Unknown,
    Clear,
    MostlyClear,
    PartlyCloudy,
    Overcast,
    Fog,
    FreezingFog,
    LightDrizzle,
    Drizzle,
    HeavyDrizzle,
    LightFreezingDrizzle,
    FreezingDrizzle,
    LightRain,
    Rain,
    HeavyRain,
    LightFreezingRain,
    FreezingRain,
    LightSnow,
    Snow,
    HeavySnow,
    SnowGrains,
    LightShowers,
    Showers,
    HeavyShowers,
    LightSnowShowers,
    HeavySnowShowers,
    Thunderstorm,
    ThunderstormHail,
    ThunderstormHeavyHail,
}

internal sealed class WeatherConditionConverter()
    : JsonStringEnumConverter<WeatherCondition>(JsonNamingPolicy.KebabCaseLower);
