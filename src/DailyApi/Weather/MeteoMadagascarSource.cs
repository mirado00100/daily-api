using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

/// <summary>Official alerts for Madagascar, from the English feed listed by the World Meteorological Organization. See docs/adr/0005.</summary>
internal sealed class MeteoMadagascarSource(IHttpClientFactory clients, IOptions<WeatherOptions> options) : IAlertSource
{
    /// <summary>Real files are under 20 KB.</summary>
    public const int MaxFileSize = 2 * 1024 * 1024;

    private const string Folder = "https://cap-sources.s3.amazonaws.com/mg-meteo-en/";
    private const int SimultaneousDownloads = 6;

    /// <summary>
    /// Madagascar, its islands and its seas, drawn by hand around the areas of real alerts.
    /// Leaves out Mayotte, the Comoros and Réunion.
    /// </summary>
    private static readonly PolygonShape Madagascar = new(
    [
        new(-11.0, 48.8), new(-11.0, 50.2), new(-13.0, 51.2), new(-15.0, 51.8), new(-17.0, 51.2), new(-20.0, 50.2),
        new(-23.0, 49.2), new(-25.2, 48.4), new(-26.8, 47.0), new(-27.2, 45.0), new(-26.4, 43.2), new(-24.0, 42.0),
        new(-22.0, 41.8), new(-20.0, 42.2), new(-17.5, 42.6), new(-15.6, 43.6), new(-14.6, 45.8), new(-13.6, 46.8),
        new(-12.3, 47.6),
    ]);

    // A published file never changes: an update is a new file.
    private readonly ConcurrentDictionary<Uri, CapMessage> _files = new();

    public WeatherSourceCredit Credit { get; } = new(
        "Météo Madagascar",
        new Uri("http://www.meteomadagascar.mg/"),
        "Public domain",
        LicenceUrl: null,
        "Fields renamed, and contact details left out. The text of the alerts is unchanged.");

    public bool Covers(Position position) => Madagascar.Contains(position);

    public async Task<IReadOnlyList<MappedAlert>> GetAlertsAsync()
    {
        try
        {
            // Callers may be waiting, so the limit is for the feed and all its files together. Files already read are kept for the next attempt.
            using var limit = new CancellationTokenSource(options.Value.Timeout);
            var messages = await ReadFeedAsync(limit.Token);
            return [.. messages
                .Where(message => !messages.Any(other => other.MakesObsolete(message)))
                .SelectMany(message => message.Alerts)];
        }
        // Whatever goes wrong with an outside response is the source's failure.
        catch (Exception exception)
        {
            throw new WeatherSourceException("Météo Madagascar's alerts can't be read.", SourceFailures.Classify(exception), exception);
        }
    }

    private async Task<List<CapMessage>> ReadFeedAsync(CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(nameof(MeteoMadagascarSource));
        var feed = await ReadXmlAsync(client, new Uri($"{Folder}rss.xml"), cancellationToken);
        var channel = feed.Root is { Name.LocalName: "rss" } root ? root.Element("channel") : null;
        var links = (channel ?? throw new InvalidDataException("This is not an alert feed."))
            .Elements("item")
            .Select(ReadLink)
            .Distinct()
            .ToList();

        await Parallel.ForEachAsync(
            links.Where(link => !_files.ContainsKey(link)),
            new ParallelOptions { MaxDegreeOfParallelism = SimultaneousDownloads, CancellationToken = cancellationToken },
            async (link, token) => _files[link] = CapMessage.Read(await ReadXmlAsync(client, link, token)));

        // Only once the whole feed is read, so that a slow feed keeps its files and gets further each time.
        foreach (var old in _files.Keys.Except(links))
        {
            _files.TryRemove(old, out _);
        }

        return [.. links.Select(link => _files[link])];
    }

    /// <summary>Only follows links to the feed's own folder, so that a feed can't send us elsewhere.</summary>
    private static Uri ReadLink(XElement item) =>
        Uri.TryCreate(item.Element("link")?.Value.Trim(), UriKind.Absolute, out var link)
            && link.AbsoluteUri.StartsWith(Folder, StringComparison.Ordinal)
            ? link
            : throw new InvalidDataException("An alert's address is missing or not in the feed's folder.");

    private static async Task<XDocument> ReadXmlAsync(HttpClient client, Uri uri, CancellationToken cancellationToken)
    {
        // Downloads the whole file first, so that the client's time and size limits cover all of it.
        using var content = new MemoryStream(await client.GetByteArrayAsync(uri, cancellationToken));
        using var reader = XmlReader.Create(content, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }
}
