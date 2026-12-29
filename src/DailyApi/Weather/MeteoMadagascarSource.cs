using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Options;

namespace DailyApi.Weather;

/// <summary>Official alerts for Madagascar, from the feeds listed by the World Meteorological Organization. See docs/adr/0005.</summary>
internal sealed partial class MeteoMadagascarSource(
    IHttpClientFactory clients,
    TimeProvider time,
    IOptions<WeatherOptions> options,
    ILogger<MeteoMadagascarSource> logger)
    : IAlertSource
{
    /// <summary>Real files are under 20 KB.</summary>
    public const int MaxFileSize = 2 * 1024 * 1024;

    private const string Folders = "https://cap-sources.s3.amazonaws.com/mg-meteo-";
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
    private readonly ConcurrentDictionary<Uri, CapMessage> _messages = new();

    private (Dictionary<Uri, CapMessage> Messages, DateTimeOffset RetrievedAt) _lastFrench = ([], DateTimeOffset.MinValue);

    private bool _hasAnswered;

    public WeatherSourceCredit Credit { get; } = new(
        "Météo Madagascar",
        new Uri("http://www.meteomadagascar.mg/"),
        "Public domain",
        LicenceUrl: null,
        "Fields renamed, and contact details left out. The text of the alerts is unchanged.");

    public bool Covers(Position position) => Madagascar.Contains(position);

    public async Task<IReadOnlyList<MappedAlert>> GetAlertsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var start = time.GetTimestamp();
            using var frenchLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var french = ReadFrenchAsync(frenchLimit.Token, cancellationToken);
            using var englishLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            // Callers may be waiting, so the limit is for the feed and all its files together. Files already read are kept for the next attempt.
            englishLimit.CancelAfter(options.Value.Timeout);
            Dictionary<Uri, CapMessage> english;
            try
            {
                english = await ReadFeedAsync("en", englishLimit.Token);
            }
            catch
            {
                // Left running, it could mix its files with those of the next attempt.
                await frenchLimit.CancelAsync();
                await french;
                throw;
            }

            // Once there are known alerts, callers wait for RefreshWait at most: a slow French feed must stop well before that, or they miss new English alerts.
            // The first time, they wait for as long as it takes, so the French feed gets more time.
            var refreshWait = options.Value.RefreshWait;
            var frenchTimeLeft = _hasAnswered ? (refreshWait / 2) - time.GetElapsedTime(start) : refreshWait;
            frenchLimit.CancelAfter(frenchTimeLeft > TimeSpan.Zero ? frenchTimeLeft : TimeSpan.Zero);
            var messages = english.Concat(await french).ToDictionary();
            _hasAnswered = true;
            return [.. messages.Values
                .Where(message => !messages.Values.Any(other => other.MakesObsolete(message)))
                .SelectMany(message => message.Alerts)];
        }
        // Whatever goes wrong with an outside response is the source's failure, except our caller cancelling.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new WeatherSourceException("Météo Madagascar's alerts can't be read.", SourceFailures.Classify(exception), exception);
        }
    }

    /// <summary>This feed has published nothing since 2023, so it must not block the English one. When it fails, its last alerts are used for a while.</summary>
    private async Task<Dictionary<Uri, CapMessage>> ReadFrenchAsync(CancellationToken limit, CancellationToken cancellationToken)
    {
        try
        {
            _lastFrench = (await ReadFeedAsync("fr", limit), time.GetUtcNow());
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogFrenchFailed(exception);
            if (time.GetUtcNow() - _lastFrench.RetrievedAt > options.Value.AlertsMaxStaleAge)
            {
                _lastFrench = ([], DateTimeOffset.MinValue);
            }
        }

        return _lastFrench.Messages;
    }

    private async Task<Dictionary<Uri, CapMessage>> ReadFeedAsync(string language, CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(nameof(MeteoMadagascarSource));
        var folder = $"{Folders}{language}/";
        var feed = await ReadXmlAsync(client, new Uri($"{folder}rss.xml"), cancellationToken);
        var channel = feed.Root is { Name.LocalName: "rss" } root ? root.Element("channel") : null;
        var links = (channel ?? throw new InvalidDataException("This is not an alert feed."))
            .Elements("item")
            .Select(item => ReadLink(item, folder))
            .Distinct()
            .ToList();

        await Parallel.ForEachAsync(
            links.Where(link => !_messages.ContainsKey(link)),
            new ParallelOptions { MaxDegreeOfParallelism = SimultaneousDownloads, CancellationToken = cancellationToken },
            async (link, token) => _messages[link] = CapMessage.Read(await ReadXmlAsync(client, link, token), language));
        var messages = links.ToDictionary(link => link, link => _messages[link]);

        // Only once the whole feed is read, so that a slow feed keeps its files and gets further each time.
        foreach (var old in _messages.Keys.Where(link => IsIn(folder, link) && !messages.ContainsKey(link)))
        {
            _messages.TryRemove(old, out _);
        }

        return messages;
    }

    /// <summary>Only follows links to the feed's own folder, so that a feed can't send us elsewhere.</summary>
    private static Uri ReadLink(XElement item, string folder) =>
        Uri.TryCreate(item.Element("link")?.Value.Trim(), UriKind.Absolute, out var link)
            && IsIn(folder, link)
            ? link
            : throw new InvalidDataException("An alert's address is missing or not in the feed's folder.");

    private static bool IsIn(string folder, Uri link) => link.AbsoluteUri.StartsWith(folder, StringComparison.Ordinal);

    private static async Task<XDocument> ReadXmlAsync(HttpClient client, Uri uri, CancellationToken cancellationToken)
    {
        // Downloads the whole file first, so that the client's time and size limits cover all of it.
        using var content = new MemoryStream(await client.GetByteArrayAsync(uri, cancellationToken));
        using var reader = XmlReader.Create(content, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(reader);
    }

    [LoggerMessage(LogLevel.Warning, "Météo Madagascar's French alert feed can't be read, so its last known alerts are used for a while")]
    private partial void LogFrenchFailed(Exception exception);
}
