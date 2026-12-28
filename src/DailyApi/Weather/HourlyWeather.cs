using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record HourlyWeather(
    [property: Description("Start of the hour, in the place's local time.")] DateTimeOffset Time,
    [property: Description("Air temperature at the start of the hour, in °C.")] double? Temperature,
    WeatherCondition Condition,
    [property: Description("Chance of rain or snow during the hour, in %.")] double? PrecipitationChance,
    [property: Description("Rain and melted snow during the hour, in mm.")] double? Precipitation,
    [property: Description("Wind speed, in km/h.")] double? WindSpeed,
    [property: Description("Direction the wind comes from, in degrees. 0 is north, 90 is east.")] double? WindDirection);
