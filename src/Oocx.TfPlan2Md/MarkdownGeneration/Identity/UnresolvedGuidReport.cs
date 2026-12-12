using System.Collections.Generic;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Identity;

/// <summary>
/// One identifier that resolution considered but could not name, with every place it appears.
/// </summary>
/// <param name="Id">The identifier in lower case.</param>
/// <param name="Paths">The occurrences as <c>&lt;resource address&gt;: &lt;attribute path&gt;</c>, sorted and unique.</param>
internal sealed record UnresolvedGuidEntry(string Id, IReadOnlyList<string> Paths);

/// <summary>
/// The content of the <c>--unresolved-guids</c> file.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Unresolved GUIDs file).
/// </summary>
/// <param name="Unresolved">The entries, sorted by identifier.</param>
internal sealed record UnresolvedGuidReport(IReadOnlyList<UnresolvedGuidEntry> Unresolved)
{
    /// <summary>
    /// Serializes the report as indented JSON.
    /// </summary>
    /// <returns>The JSON text.</returns>
    internal string Serialize()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteStartArray("unresolved");
            foreach (var entry in Unresolved)
            {
                writer.WriteStartObject();
                writer.WriteString("id", entry.Id);
                writer.WriteStartArray("paths");
                foreach (var path in entry.Paths)
                {
                    writer.WriteStringValue(path);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length) + "\n";
    }

    /// <summary>Gets options that keep quotes in addresses readable (<c>\"</c> instead of <c>\u0022</c>).</summary>
    private static JsonWriterOptions WriterOptions { get; } = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
