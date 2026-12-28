namespace DailyApi.Weather;

internal interface IAlertShape
{
    bool Contains(Position position);
}

/// <param name="Corners">In order around the shape. The last one joins the first.</param>
internal sealed record PolygonShape(IReadOnlyList<Position> Corners) : IAlertShape
{
    /// <summary>Counts the sides crossed by a line going east from the position: an odd number means inside.</summary>
    public bool Contains(Position position)
    {
        var inside = false;
        for (var (i, previous) = (0, Corners.Count - 1); i < Corners.Count; previous = i++)
        {
            var (a, b) = (Corners[i], Corners[previous]);
            if (a.Latitude > position.Latitude != b.Latitude > position.Latitude
                && position.Longitude < a.Longitude
                    + ((b.Longitude - a.Longitude) * (position.Latitude - a.Latitude) / (b.Latitude - a.Latitude)))
            {
                inside = !inside;
            }
        }

        return inside;
    }
}

internal sealed record CircleShape(Position Centre, double RadiusInKm) : IAlertShape
{
    private const double EarthRadiusInKm = 6371;

    /// <summary>Measures the distance over the globe, with the haversine formula.</summary>
    public bool Contains(Position position)
    {
        var latitude = double.DegreesToRadians(position.Latitude - Centre.Latitude);
        var longitude = double.DegreesToRadians(position.Longitude - Centre.Longitude);
        var chord = Math.Pow(Math.Sin(latitude / 2), 2)
            + (Math.Cos(double.DegreesToRadians(Centre.Latitude)) * Math.Cos(double.DegreesToRadians(position.Latitude))
                * Math.Pow(Math.Sin(longitude / 2), 2));
        return 2 * EarthRadiusInKm * Math.Asin(Math.Min(1, Math.Sqrt(chord))) <= RadiusInKm;
    }
}
