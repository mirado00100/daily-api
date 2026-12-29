using System.Globalization;
using System.Xml.Linq;

namespace DailyApi.Weather;

/// <summary>
/// One file in the Common Alerting Protocol, https://docs.oasis-open.org/emergency/cap/v1.2/.
/// Anything unclear in it is an error: skipping an alert could make someone think they are safe.
/// </summary>
/// <param name="Id">Identifier that later messages use to update or cancel this one.</param>
/// <param name="Sent">When it was sent. Null for a test or a message for a restricted group.</param>
/// <param name="Replaces">Identifiers of the alerts that this one updates or cancels.</param>
/// <param name="Alerts">One for each language. Empty for a cancellation, a test or a message for a restricted group.</param>
internal sealed record CapMessage(string Id, DateTimeOffset? Sent, IReadOnlyList<string> Replaces, IReadOnlyList<MappedAlert> Alerts)
{
    private const int FewestPolygonPoints = 4;

    // The protocol says that an alert without a language is in English.
    private const string DefaultLanguage = "en";

    // An offset from UTC is required: guessing it could shift an alert by hours.
    private static readonly string[] DateFormats = ["yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    // Every value that the protocol defines. Any other one is an error, since it could hide a real alert.
    private static readonly string[] Statuses = ["Actual", "Exercise", "System", "Test", "Draft"];
    private static readonly string[] Scopes = ["Public", "Restricted", "Private"];
    private static readonly string[] Types = ["Alert", "Update", "Cancel", "Ack", "Error"];

    public static CapMessage Read(XDocument document)
    {
        var alert = document.Root is { Name.LocalName: "alert" } root ? root : throw new InvalidDataException("This is not an alert.");
        var id = Require(alert, "identifier");
        if (RequireOneOf(alert, "status", Statuses) != "Actual" || RequireOneOf(alert, "scope", Scopes) != "Public")
        {
            // Nobody will see it, so nothing in it may block the real alerts.
            return new CapMessage(id, null, [], []);
        }

        var sent = ReadDate(alert, "sent") ?? throw new InvalidDataException("The alert has no date.");
        var type = RequireOneOf(alert, "msgType", Types);
        var isCurrent = type is "Alert" or "Update";
        var details = Children(alert, "info").ToList();
        if (isCurrent && details.Count == 0)
        {
            throw new InvalidDataException("The alert has no details.");
        }

        return new CapMessage(
            id,
            sent,
            type is "Update" or "Cancel" ? [.. ReadReplaced(alert)] : [],
            isCurrent ? [.. details.Select(info => ReadDetails(info, id, sent))] : []);
    }

    /// <summary>An update can have the same identifier as the alert it replaces. Then only the older one is out of date.</summary>
    public bool MakesObsolete(CapMessage other) =>
        Replaces.Contains(other.Id, StringComparer.Ordinal) && (other.Id != Id || other.Sent < Sent);

    private static MappedAlert ReadDetails(XElement info, string id, DateTimeOffset sent)
    {
        var areas = Children(info, "area").ToList();
        var shapes = areas.Select(area => ReadShapes(area).ToList()).ToList();
        return new MappedAlert(
            new WeatherAlert(
                id,
                (Find(info, "language") ?? DefaultLanguage).Split('-')[0].ToLowerInvariant(),
                Require(info, "event"),
                ReadLevel(info, "severity", AlertSeverity.Unknown),
                ReadLevel(info, "urgency", AlertUrgency.Unknown),
                ReadLevel(info, "certainty", AlertCertainty.Unknown),
                Find(info, "headline"),
                Find(info, "description"),
                Find(info, "instruction"),
                areas.Count == 0 ? null : string.Join(", ", areas.Select(area => Find(area, "areaDesc")).OfType<string>()),
                Find(info, "senderName"),
                ReadWebAddress(info),
                sent,
                ReadDate(info, "onset"),
                ReadDate(info, "expires")),
            // One area without a shape makes the whole extent unknown.
            shapes.Any(shape => shape.Count == 0) ? [] : [.. shapes.SelectMany(shape => shape)]);
    }

    /// <summary>References look like "sender,identifier,date", separated by spaces.</summary>
    private static IEnumerable<string> ReadReplaced(XElement alert) =>
        SplitWords(Find(alert, "references") ?? "")
            .Select(reference => reference.Split(',') is [_, var id, _]
                ? id
                : throw new InvalidDataException("A reference to another alert can't be read."));

    /// <summary>Leaves out shapes without a surface: they would hide the alert from everyone. They stand for an area that wasn't drawn.</summary>
    private static IEnumerable<IAlertShape> ReadShapes(XElement area)
    {
        foreach (var polygon in Children(area, "polygon"))
        {
            var corners = SplitWords(polygon.Value).Select(ReadPosition).ToList();
            var shape = corners.Count >= FewestPolygonPoints
                ? new PolygonShape(corners)
                : throw new InvalidDataException("A polygon has too few points.");
            if (shape.HasSurface)
            {
                yield return shape;
            }
        }

        foreach (var circle in Children(area, "circle"))
        {
            var shape = SplitWords(circle.Value) is [var centre, var radius]
                ? new CircleShape(ReadPosition(centre), ReadNumber(radius, 0, double.MaxValue))
                : throw new InvalidDataException("A circle can't be read.");
            if (shape.RadiusInKm > 0)
            {
                yield return shape;
            }
        }
    }

    private static Position ReadPosition(string text) =>
        text.Split(',') is [var latitude, var longitude]
            ? new Position(ReadNumber(latitude, -90, 90), ReadNumber(longitude, -180, 180))
            : throw new InvalidDataException("A position can't be read.");

    private static double ReadNumber(string text, double min, double max) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number >= min && number <= max
            ? number
            : throw new InvalidDataException("A number can't be read or is out of range.");

    private static DateTimeOffset? ReadDate(XElement parent, string name)
    {
        if (Find(parent, name) is not { } text)
        {
            return null;
        }

        return DateTimeOffset.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date)
            ? date
            : throw new InvalidDataException("A date can't be read.");
    }

    /// <summary>Compares names, because parsing an enum would also accept numbers.</summary>
    private static T ReadLevel<T>(XElement info, string name, T unknown)
        where T : struct, Enum
    {
        var text = Find(info, name);
        foreach (var level in Enum.GetValues<T>())
        {
            if (string.Equals(level.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return level;
            }
        }

        return unknown;
    }

    /// <summary>Only web addresses, since clients may show it as a link.</summary>
    private static Uri? ReadWebAddress(XElement info) =>
        Uri.TryCreate(Find(info, "web"), UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps)
            ? url
            : null;

    private static string[] SplitWords(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static IEnumerable<XElement> Children(XElement parent, string name) => parent.Elements(parent.Name.Namespace + name);

    private static string? Find(XElement parent, string name) =>
        Children(parent, name).FirstOrDefault()?.Value.Trim() is { Length: > 0 } text ? text : null;

    private static string Require(XElement parent, string name) =>
        Find(parent, name) ?? throw new InvalidDataException($"The alert has no {name}.");

    /// <summary>Ignores case, and returns the value as the protocol writes it.</summary>
    private static string RequireOneOf(XElement parent, string name, string[] values)
    {
        var text = Require(parent, name);
        return Array.Find(values, value => string.Equals(value, text, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"The alert has an unknown {name}.");
    }
}
