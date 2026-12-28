namespace DailyApi.Weather;

/// <summary>An exact position. <see cref="Coordinates"/> is the rounded one, for weather.</summary>
internal readonly record struct Position(double Latitude, double Longitude);
