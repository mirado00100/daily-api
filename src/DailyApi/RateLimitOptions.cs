using System.ComponentModel.DataAnnotations;

namespace DailyApi;

internal sealed class RateLimitOptions
{
    [Range(1, int.MaxValue)]
    public int RequestsPerMinute { get; set; } = 60;
}
