using System.IO;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Reads and writes <see cref="SensitiveMarkNode"/> in the JSON form of <c>before_sensitive</c> and <c>after_sensitive</c>.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitiveMarkJson
{
    /// <summary>
    /// Copies a sensitivity structure.
    /// </summary>
    /// <param name="marks">The structure, or anything else for a state without marks.</param>
    /// <returns>The copy.</returns>
    internal static SensitiveMarkNode Read(object? marks)
    {
        var node = new SensitiveMarkNode();
        ReadInto(node, marks);
        return node;
    }

    /// <summary>
    /// Adds the marks of a sensitivity structure to a node.
    /// </summary>
    /// <param name="node">The node to add the marks to.</param>
    /// <param name="marks">The structure, or anything else for a state without marks.</param>
    internal static void ReadInto(SensitiveMarkNode node, object? marks)
    {
        if (marks is JsonElement element)
        {
            ReadInto(node, element);
        }
    }

    /// <summary>
    /// Converts marks to the JSON form Terraform uses.
    /// </summary>
    /// <param name="node">The marks.</param>
    /// <returns>The sensitivity structure.</returns>
    internal static JsonElement ToJson(SensitiveMarkNode node)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            Write(writer, node);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Copies the marks of one JSON element into a node.
    /// </summary>
    private static void ReadInto(SensitiveMarkNode node, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.True:
                node.Mark();
                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    ReadInto(node.Property(property.Name), property.Value);
                }

                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    ReadInto(node.Item(index++), item);
                }

                break;
        }
    }

    /// <summary>
    /// Writes the marks. A marked value is written as <c>true</c>, because the mark covers everything in it.
    /// </summary>
    private static void Write(Utf8JsonWriter writer, SensitiveMarkNode node)
    {
        if (node.IsMarked)
        {
            writer.WriteBooleanValue(true);
        }
        else if (node.Items.Count > 0)
        {
            writer.WriteStartArray();
            foreach (var item in node.Items)
            {
                Write(writer, item);
            }

            writer.WriteEndArray();
        }
        else if (node.Properties.Count > 0)
        {
            writer.WriteStartObject();
            foreach (var (name, property) in node.Properties)
            {
                writer.WritePropertyName(name);
                Write(writer, property);
            }

            writer.WriteEndObject();
        }
        else
        {
            writer.WriteBooleanValue(false);
        }
    }
}
