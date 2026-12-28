using System.Text.Json;
using System.Text.Json.Serialization;

namespace DailyApi.Weather;

/// <summary>Sends an enum value such as LightRain as "light-rain".</summary>
internal sealed class KebabCaseEnumConverter<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.KebabCaseLower)
    where T : struct, Enum;
