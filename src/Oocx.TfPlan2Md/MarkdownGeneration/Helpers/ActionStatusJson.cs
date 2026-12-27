using System.Text;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Writes the status and diagnostics of an action invocation as the markdown report shows them.
/// </summary>
internal static class ActionStatusJson
{
    /// <summary>
    /// Returns the status and diagnostics as indented JSON.
    /// </summary>
    /// <param name="invocation">The invocation.</param>
    /// <returns>The JSON, or <c>null</c> when the plan has neither.</returns>
    internal static string? Write(ActionInvocation invocation)
    {
        if (invocation.Status is null && invocation.Diagnostics is null)
        {
            return null;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            if (invocation.Status is { } status)
            {
                writer.WritePropertyName("status");
                status.WriteTo(writer);
            }

            if (invocation.Diagnostics is { } diagnostics)
            {
                writer.WritePropertyName("diagnostics");
                diagnostics.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
