using System.Collections.Concurrent;
using System.Net;
using System.Security;
using System.Text;

namespace DailyApi.Tests;

/// <summary>Stands in for Météo Madagascar's two alert feeds, and the files they link to.</summary>
internal sealed class FakeAlertFeeds : HttpMessageHandler
{
    public const string EnglishFeed = Host + "/mg-meteo-en/rss.xml";
    public const string FrenchFeed = Host + "/mg-meteo-fr/rss.xml";

    private const string Host = "https://cap-sources.s3.amazonaws.com";

    private readonly ConcurrentQueue<string> _requests = new();

    public IReadOnlyCollection<string> Requests => _requests;

    public List<FakeAlert> Alerts { get; } = [];

    /// <summary>Answers to give in place of the normal ones, by address.</summary>
    public Dictionary<string, Func<CancellationToken, Task<HttpResponseMessage>>> Overrides { get; } = [];

    public static Task<HttpResponseMessage> Xml(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "text/xml") });

    public static string UrlOf(FakeAlert alert) => alert.Url ?? $"{Host}/mg-meteo-{alert.Language}/{alert.Id}.xml";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        _requests.Enqueue(url);
        if (Overrides.TryGetValue(url, out var respond))
        {
            return respond(cancellationToken);
        }

        return url switch
        {
            EnglishFeed => Xml(Feed("en")),
            FrenchFeed => Xml(Feed("fr")),
            _ => Alerts.Find(alert => UrlOf(alert) == url) is { } found ? Xml(found.ToXml()) : Xml("", HttpStatusCode.NotFound),
        };
    }

    private string Feed(string language)
    {
        var items = Alerts.Where(alert => alert.Language == language)
            .Select(alert => $"<item><title>{alert.Event}</title><link>{SecurityElement.Escape(UrlOf(alert))}</link></item>");
        return $"""<?xml version="1.0" encoding="UTF-8"?><rss version="2.0"><channel><title>Alerts</title>{string.Concat(items)}</channel></rss>""";
    }
}

/// <summary>One alert in the CAP format. By default it is in force on <see cref="FakeClock"/>'s first day, around Antananarivo.</summary>
internal sealed record FakeAlert(string Id)
{
    public const string AroundAntananarivo = "-18,47 -18,48 -20,48 -20,47 -18,47";
    public const string FarSouth = "-24,45 -24,47 -26,47 -26,45 -24,45";

    public string Language { get; init; } = "en";

    public string? Url { get; init; }

    public string Status { get; init; } = "Actual";

    public string Scope { get; init; } = "Public";

    public string Type { get; init; } = "Alert";

    public string[] Replaces { get; init; } = [];

    /// <summary>When the replaced alerts were sent, according to this one.</summary>
    public string ReplacedSent { get; init; } = "2026-12-24T10:00:00+03:00";

    public string Event { get; init; } = "Strong wind";

    public string Severity { get; init; } = "Moderate";

    public string Sent { get; init; } = "2026-12-24T10:00:00+03:00";

    public string? Onset { get; init; } = "2026-12-24T12:00:00+03:00";

    public string? Expires { get; init; } = "2026-12-25T00:00:00+03:00";

    public string Details { get; init; } = "";

    public string Areas { get; init; } = $"<cap:area><cap:areaDesc>Central highlands</cap:areaDesc><cap:polygon>{AroundAntananarivo}</cap:polygon></cap:area>";

    public string ToXml() => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <cap:alert xmlns:cap="urn:oasis:names:tc:emergency:cap:1.2">
          <cap:identifier>{Id}</cap:identifier>
          <cap:sender>sender@example.org</cap:sender>
          <cap:sent>{Sent}</cap:sent>
          <cap:status>{Status}</cap:status>
          <cap:msgType>{Type}</cap:msgType>
          <cap:scope>{Scope}</cap:scope>
          <cap:references>{string.Join(' ', Replaces.Select(id => $"sender@example.org,{id},{ReplacedSent}"))}</cap:references>
          <cap:info>
            <cap:language>{Language}</cap:language>
            <cap:category>Met</cap:category>
            <cap:event>{Event}</cap:event>
            <cap:urgency>Immediate</cap:urgency>
            <cap:severity>{Severity}</cap:severity>
            <cap:certainty>Observed</cap:certainty>
            {Element("onset", Onset)}
            {Element("expires", Expires)}
            {Details}
            {Areas}
          </cap:info>
        </cap:alert>
        """;

    private static string Element(string name, string? value) => value is null ? "" : $"<cap:{name}>{value}</cap:{name}>";
}
