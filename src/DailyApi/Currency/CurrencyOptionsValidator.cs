using Microsoft.Extensions.Options;

namespace DailyApi.Currency;

/// <summary>
/// Checks the limits written on <see cref="CurrencyOptions"/>, with code generated at build time.
/// ValidateDataAnnotations isn't safe here: with TimeSpan limits, it can fail when several hosts start at once in one process, as in the tests.
/// </summary>
[OptionsValidator]
internal sealed partial class CurrencyOptionsValidator : IValidateOptions<CurrencyOptions>;
