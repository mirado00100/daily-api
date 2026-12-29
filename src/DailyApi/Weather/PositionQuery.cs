using System.Globalization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DailyApi.Weather;

/// <summary>Reads and documents the "latitude" and "longitude" parameters.</summary>
internal static class PositionQuery
{
    public const string LatitudeDescription = "Latitude in decimal degrees, from -90 to 90. Give both coordinates, or neither for Antananarivo.";
    public const string LongitudeDescription = "Longitude in decimal degrees, from -180 to 180. Give both coordinates, or neither for Antananarivo.";

    private const double MaxLatitude = 90;
    private const double MaxLongitude = 180;

    private static readonly Coordinates Antananarivo = new(-18.91, 47.54);

    public static Coordinates Read(string? latitude, string? longitude, Dictionary<string, string[]> errors) =>
        string.IsNullOrWhiteSpace(latitude) && string.IsNullOrWhiteSpace(longitude)
            ? Antananarivo
            : new Coordinates(
                ReadDegrees(latitude, "latitude", MaxLatitude, errors),
                ReadDegrees(longitude, "longitude", MaxLongitude, errors));

    /// <summary>They are read as text to explain what is wrong with them, but clients must see numbers.</summary>
    public static Task Describe(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
        {
            if (parameter.Name is "latitude" or "longitude")
            {
                var max = parameter.Name == "latitude" ? MaxLatitude : MaxLongitude;
                parameter.Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.Number,
                    Format = "double",
                    Minimum = (-max).ToString(CultureInfo.InvariantCulture),
                    Maximum = max.ToString(CultureInfo.InvariantCulture),
                };
            }
        }

        return Task.CompletedTask;
    }

    private static double ReadDegrees(string? text, string parameter, double max, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            errors[parameter] = ["Give both latitude and longitude, or neither."];
            return 0;
        }

        // The comparison also refuses NaN, which is neither above nor below anything.
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees) && degrees >= -max && degrees <= max)
        {
            return degrees;
        }

        errors[parameter] = [string.Create(CultureInfo.InvariantCulture, $"'{text}' is not a number from {-max} to {max}, such as 47.54.")];
        return 0;
    }
}
