using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Indents JSON values for display, like the markdown report's large-value code blocks.
/// </summary>
/// <remarks>
/// Related feature: docs/features/013 (large values), docs/features/097-terraform-outputs.
/// </remarks>
internal static class JsonText
{
    /// <summary>JSON output options: indented, and no escaping beyond JSON's own, because the writer encodes HTML.</summary>
    private static readonly JsonWriterOptions IndentedJson = new() { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Indents a JSON object or array; returns any other text unchanged.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text to show.</returns>
    internal static string Normalize(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length == 0 || trimmed[0] is not ('{' or '['))
        {
            return value;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream, IndentedJson))
            {
                document.RootElement.WriteTo(writer);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            return value;
        }
    }
}
