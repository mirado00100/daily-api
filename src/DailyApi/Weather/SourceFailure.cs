namespace DailyApi.Weather;

/// <summary>How much of the source a failure affects, and so what to leave alone for a while.</summary>
internal enum SourceFailure
{
    /// <summary>Only the answer to this request is unusable.</summary>
    ThisRequest,

    /// <summary>The service is down, slow or in error.</summary>
    WholeService,

    /// <summary>The source refuses more requests, for all the services that share its quota.</summary>
    QuotaExceeded,
}
