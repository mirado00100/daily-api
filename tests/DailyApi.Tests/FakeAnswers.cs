using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace DailyApi.Tests;

/// <summary>Answers for the fake sources to give.</summary>
internal static class FakeAnswers
{
    public static Task<HttpResponseMessage> Json(JsonObject body) => Json(body.ToJsonString());

    public static Task<HttpResponseMessage> Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Text(body, "application/json", status);

    public static Task<HttpResponseMessage> Xml(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Text(body, "text/xml", status);

    /// <summary>No answer at all, until the API stops waiting.</summary>
    public static async Task<HttpResponseMessage> Never(CancellationToken token)
    {
        await Task.Delay(Timeout.Infinite, token);
        throw new InvalidOperationException("unreachable");
    }

    private static Task<HttpResponseMessage> Text(string body, string mediaType, HttpStatusCode status) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) });
}
