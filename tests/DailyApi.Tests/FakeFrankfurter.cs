using System.Net;
using System.Text;

namespace DailyApi.Tests;

/// <summary>Stands in for the internet: every outgoing HTTP call of the API ends here.</summary>
internal sealed class FakeFrankfurter : HttpMessageHandler
{
    public const string Rates = """
        [
          {"date":"2026-12-24","base":"EUR","quote":"MGA","rate":5000},
          {"date":"2026-12-23","base":"EUR","quote":"USD","rate":1.25},
          {"date":"2026-12-24","base":"EUR","quote":"GBP","rate":0.8}
        ]
        """;

    private int _calls;

    public int Calls => _calls;

    public Uri? LastUri { get; private set; }

    public Func<CancellationToken, Task<HttpResponseMessage>> Respond { get; set; } = _ => Json(Rates);

    public static Task<HttpResponseMessage> Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        LastUri = request.RequestUri;
        return Respond(cancellationToken);
    }
}
