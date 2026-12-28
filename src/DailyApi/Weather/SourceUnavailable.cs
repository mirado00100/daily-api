using System.Globalization;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DailyApi.Weather;

/// <summary>The answer when the source can't be asked now and nothing recent is known.</summary>
internal static class SourceUnavailable
{
    public static ProblemHttpResult Respond(HttpResponse response, TimeSpan retryAfter, string problem)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        return TypedResults.Problem(
            $"{problem} Try again after the time in the Retry-After header.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
