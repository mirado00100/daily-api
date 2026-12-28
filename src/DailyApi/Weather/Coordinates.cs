namespace DailyApi.Weather;

/// <summary>A position rounded to about one kilometre, so that nearby requests share the same weather.</summary>
internal readonly record struct Coordinates
{
    private const int Decimals = 2;

    public Coordinates(double latitude, double longitude)
    {
        Latitude = Round(latitude);
        Longitude = Round(longitude);
    }

    public double Latitude { get; }

    public double Longitude { get; }

    // Adding zero turns -0 into 0.
    private static double Round(double value) => Math.Round(value, Decimals) + 0.0;
}
