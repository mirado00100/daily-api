using System.Net;

namespace DailyApi.Weather;

/// <summary>What Open-Meteo's services have in common.</summary>
internal static class OpenMeteo
{
    public const string Licence = "CC BY 4.0";

    public static readonly Uri LicenceUrl = new("https://creativecommons.org/licenses/by/4.0/");

    public static WeatherSourceCredit CreditFor(string changes) =>
        new("Open-Meteo", new Uri("https://open-meteo.com/"), Licence, LicenceUrl, changes);

    /// <summary>A 400 blames our request. Any other error status, a timeout or a lost connection means the service is down.</summary>
    public static SourceFailure Classify(Exception exception) => exception switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => SourceFailure.QuotaExceeded,
        HttpRequestException { StatusCode: HttpStatusCode.BadRequest } => SourceFailure.ThisRequest,
        HttpRequestException or IOException or OperationCanceledException => SourceFailure.WholeService,
        _ => SourceFailure.ThisRequest,
    };
}
