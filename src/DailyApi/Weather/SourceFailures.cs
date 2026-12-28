using System.Net;

namespace DailyApi.Weather;

internal static class SourceFailures
{
    /// <summary>A 400 blames our request. Any other error status, a timeout or a lost connection means the service is down.</summary>
    public static SourceFailure Classify(Exception exception) => exception switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => SourceFailure.QuotaExceeded,
        HttpRequestException { StatusCode: HttpStatusCode.BadRequest } => SourceFailure.ThisRequest,
        HttpRequestException or IOException or OperationCanceledException => SourceFailure.WholeService,
        _ => SourceFailure.ThisRequest,
    };
}
