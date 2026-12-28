using System.ComponentModel;

namespace DailyApi.Weather;

internal sealed record CurrentWeather(
    [property: Description("Time these conditions apply to, in the place's local time.")] DateTimeOffset Time,
    [property: Description("Air temperature, in °C.")] double? Temperature,
    [property: Description("Temperature as a person feels it, in °C.")] double? FeelsLike,
    [property: Description("Relative humidity, in %.")] double? Humidity,
    [property: Description("Wind speed, in km/h.")] double? WindSpeed,
    [property: Description("Direction the wind comes from, in degrees. 0 is north, 90 is east.")] double? WindDirection,
    WeatherCondition Condition,
    [property: Description("True between sunrise and sunset.")] bool? IsDay);
