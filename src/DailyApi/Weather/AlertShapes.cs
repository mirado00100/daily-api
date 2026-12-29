namespace DailyApi.Weather;

internal interface IAlertShape
{
    bool Contains(Position position);
}

/// <param name="Corners">In order around the shape. The last one joins the first.</param>
internal sealed record PolygonShape(IReadOnlyList<Position> Corners) : IAlertShape
{
    // In degrees, about 100 m: far narrower than any real area, and wider than what rounding adds to a line.
    private const double SmallestWidth = 0.001;

    /// <summary>Whether there is room inside, next to at least one side. There is none when the corners only draw a point or a line.</summary>
    public bool HasSurface => Corners.Zip(Corners.Skip(1), HasRoomBeside).Any(hasRoom => hasRoom);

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

    private bool HasRoomBeside(Position start, Position end)
    {
        var (north, east) = (end.Latitude - start.Latitude, end.Longitude - start.Longitude);
        var length = Math.Sqrt((north * north) + (east * east));
        if (length == 0)
        {
            return false;
        }

        // From the middle of the side, one step to its left and one to its right.
        var (latitude, longitude) = ((start.Latitude + end.Latitude) / 2, (start.Longitude + end.Longitude) / 2);
        var (stepNorth, stepEast) = (east / length * SmallestWidth, -north / length * SmallestWidth);
        return Contains(new Position(latitude + stepNorth, longitude + stepEast))
            || Contains(new Position(latitude - stepNorth, longitude - stepEast));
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
