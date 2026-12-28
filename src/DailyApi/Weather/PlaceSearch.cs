namespace DailyApi.Weather;

/// <summary>A name to look for and the language of the answer. "Paris" and "PARIS" are the same search.</summary>
internal readonly record struct PlaceSearch(string Name, string Language)
{
    public bool Equals(PlaceSearch other) =>
        string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Language, other.Language, StringComparison.Ordinal);

    public override int GetHashCode() =>
        HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Name), StringComparer.Ordinal.GetHashCode(Language));
}
