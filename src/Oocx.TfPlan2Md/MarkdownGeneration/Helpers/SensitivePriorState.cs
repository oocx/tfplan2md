using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Adds the marks of changed and drifted resources to the plan's <c>prior_state</c>. The report reads resource names and
/// the values of managed child resources from there, and its marks can be incomplete, for example when the plan makes an
/// attribute sensitive.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
internal static class SensitivePriorState
{
    /// <summary>The property of a state resource that holds its marks.</summary>
    private const string SensitiveValues = "sensitive_values";

    /// <summary>
    /// Returns the prior state with the marks of the changes, or the same element when it has them all.
    /// </summary>
    /// <param name="priorState">The <c>prior_state</c> element.</param>
    /// <param name="changes">The planned changes, with shared marks.</param>
    /// <param name="drift">The drifted resources, with shared marks.</param>
    /// <returns>The prior state to build the report from.</returns>
    internal static JsonElement? Share(JsonElement? priorState, IReadOnlyList<ResourceChange> changes, IReadOnlyList<ResourceChange> drift)
    {
        var marks = SensitiveMarksByAddress.Collect(changes, drift);
        if (priorState is not { ValueKind: JsonValueKind.Object } state || marks.Count == 0)
        {
            return priorState;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            Write(writer, state, marks);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Copies a part of the state. Only objects and lists on the way to the resources are rebuilt.
    /// </summary>
    private static void Write(Utf8JsonWriter writer, JsonElement element, Dictionary<string, SensitiveMarkNode> marks)
    {
        writer.WriteStartObject();
        foreach (var property in element.EnumerateObject())
        {
            writer.WritePropertyName(property.Name);
            if (property.Name is "values" or "root_module" && property.Value.ValueKind == JsonValueKind.Object)
            {
                Write(writer, property.Value, marks);
            }
            else if (property.Name is "resources" or "child_modules" && property.Value.ValueKind == JsonValueKind.Array)
            {
                writer.WriteStartArray();
                foreach (var item in property.Value.EnumerateArray())
                {
                    WriteItem(writer, item, property.Name == "resources", marks);
                }

                writer.WriteEndArray();
            }
            else
            {
                property.Value.WriteTo(writer);
            }
        }

        writer.WriteEndObject();
    }

    /// <summary>
    /// Copies a resource with its complete marks, or a child module.
    /// </summary>
    private static void WriteItem(Utf8JsonWriter writer, JsonElement item, bool isResource, Dictionary<string, SensitiveMarkNode> marks)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            item.WriteTo(writer);
        }
        else if (!isResource)
        {
            Write(writer, item, marks);
        }
        else if (item.TryGetProperty("address", out var address)
            && address.ValueKind == JsonValueKind.String
            && marks.TryGetValue(address.GetString()!, out var resourceMarks))
        {
            WriteResource(writer, item, resourceMarks);
        }
        else
        {
            item.WriteTo(writer);
        }
    }

    /// <summary>
    /// Copies a resource and adds marks to its own ones.
    /// </summary>
    private static void WriteResource(Utf8JsonWriter writer, JsonElement resource, SensitiveMarkNode marks)
    {
        var all = SensitiveMarkJson.Read(resource.TryGetProperty(SensitiveValues, out var own) ? own : null);
        SensitiveMarkJson.ReadInto(all, SensitiveMarkJson.ToJson(marks));
        writer.WriteStartObject();
        foreach (var property in resource.EnumerateObject())
        {
            if (property.Name != SensitiveValues)
            {
                property.WriteTo(writer);
            }
        }

        writer.WritePropertyName(SensitiveValues);
        SensitiveMarkJson.ToJson(all).WriteTo(writer);
        writer.WriteEndObject();
    }
}
