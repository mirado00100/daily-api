using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace DailyApi.Weather;

/// <summary>Reads and documents the "language" parameter.</summary>
internal static class LanguageQuery
{
    private const string Default = "fr";

    private static readonly string[] Languages = [Default, "en"];

    public static string Read(string? text, Dictionary<string, string[]> errors)
    {
        var language = string.IsNullOrWhiteSpace(text) ? Default : text.Trim().ToLowerInvariant();
        if (!Languages.Contains(language, StringComparer.Ordinal))
        {
            errors["language"] = [$"'{language}' is not available. Use {string.Join(" or ", Languages)}."];
        }

        return language;
    }

    /// <summary>It is read as text to explain what is wrong with it, but clients must see the choices.</summary>
    public static Task Describe(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.Parameters?.OfType<OpenApiParameter>().FirstOrDefault(parameter => parameter.Name == "language") is { } parameter)
        {
            parameter.Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Enum = [.. Languages.Select(language => (JsonNode)language)],
                Default = Default,
            };
        }

        return Task.CompletedTask;
    }
}
