using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace DailyApi.Tests;

/// <summary>Answers for the fake sources to give.</summary>
internal static class FakeAnswers
{
    public static Task<HttpResponseMessage> Json(JsonObject body) => Json(body.ToJsonString());

    public static Task<HttpResponseMessage> Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });

    /// <summary>No answer at all, until the API stops waiting.</summary>
    public static async Task<HttpResponseMessage> Never(CancellationToken token)
    {
        await Task.Delay(Timeout.Infinite, token);
        throw new InvalidOperationException("unreachable");
    }
}
