using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record DailyWeather(
    [property: Description("Day at the place.")] DateOnly Date,
    [property: Description("Lowest air temperature, in °C.")] double? MinTemperature,
    [property: Description("Highest air temperature, in °C.")] double? MaxTemperature,
    [property: Description("The most severe condition of the day.")] WeatherCondition Condition,
    [property: Description("Highest chance of rain or snow in the day, in %.")] double? PrecipitationChance,
    [property: Description("Rain and melted snow, in mm.")] double? Precipitation,
    [property: Description("Sunrise, in the place's local time. Null when the sun stays up or down all day.")] DateTimeOffset? Sunrise,
    [property: Description("Sunset, in the place's local time. Null when the sun stays up or down all day.")] DateTimeOffset? Sunset);
