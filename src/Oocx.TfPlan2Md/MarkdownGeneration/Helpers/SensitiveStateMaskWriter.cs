using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Writes one masked state for <see cref="SensitiveStateMasker"/>.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
/// <param name="tokenFor">Returns the token for a raw scalar value.</param>
/// <param name="keepRaw">Top-level attributes copied unmasked.</param>
internal sealed class SensitiveStateMaskWriter(Func<JsonElement, string> tokenFor, IReadOnlyCollection<string> keepRaw)
{
    /// <summary>
    /// Writes <paramref name="value"/>, masking every child whose mark on either side is <c>true</c>.
    /// </summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="value">The state value at this level.</param>
    /// <param name="marks">The sensitivity structures at this level that still contain a <c>true</c> mark.</param>
    /// <param name="isRoot">Whether <paramref name="value"/> is the resource state itself.</param>
    internal void Write(Utf8JsonWriter writer, JsonElement value, List<JsonElement> marks, bool isRoot)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in value.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    if (isRoot && keepRaw.Contains(property.Name))
                    {
                        property.Value.WriteTo(writer);
                        continue;
                    }

                    var childMarks = ChildMarks(marks, mark => mark.ValueKind == JsonValueKind.Object && mark.TryGetProperty(property.Name, out var child) ? child : null);
                    WriteChild(writer, property.Value, childMarks);
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                var index = 0;
                foreach (var item in value.EnumerateArray())
                {
                    var itemIndex = index++;
                    var childMarks = ChildMarks(marks, mark => mark.ValueKind == JsonValueKind.Array && itemIndex < mark.GetArrayLength() ? mark[itemIndex] : null);
                    WriteChild(writer, item, childMarks);
                }

                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                // The marks are inside a JSON text, which is written as one value.
                WriteSensitive(writer, value);
                break;
            default:
                value.WriteTo(writer);
                break;
        }
    }

    /// <summary>
    /// Writes a value beneath a sensitive mark: the shape stays, every scalar becomes a token.
    /// </summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="value">The sensitive value.</param>
    /// <param name="isRoot">Whether <paramref name="value"/> is the resource state itself.</param>
    internal void WriteSensitive(Utf8JsonWriter writer, JsonElement value, bool isRoot = false)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in value.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);
                    if (isRoot && keepRaw.Contains(property.Name))
                    {
                        property.Value.WriteTo(writer);
                    }
                    else
                    {
                        WriteSensitive(writer, property.Value);
                    }
                }

                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in value.EnumerateArray())
                {
                    WriteSensitive(writer, item);
                }

                writer.WriteEndArray();
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                writer.WriteNullValue();
                break;
            case JsonValueKind.String when value.GetString()!.Length == 0:
                // An empty value, like null, shows as "no value", so views keep their columns.
                value.WriteTo(writer);
                break;
            default:
                writer.WriteStringValue(tokenFor(value));
                break;
        }
    }

    /// <summary>
    /// Writes a child value, masked when its marks make it sensitive.
    /// </summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="value">The child value.</param>
    /// <param name="childMarks">The child's marks, or <c>null</c> when the whole child is sensitive.</param>
    private void WriteChild(Utf8JsonWriter writer, JsonElement value, List<JsonElement>? childMarks)
    {
        if (childMarks is null)
        {
            WriteSensitive(writer, value);
        }
        else if (childMarks.Count == 0)
        {
            value.WriteTo(writer);
        }
        else
        {
            Write(writer, value, childMarks, isRoot: false);
        }
    }

    /// <summary>
    /// Resolves the marks of one child, or returns <c>null</c> when a mark makes the whole child sensitive.
    /// </summary>
    /// <param name="marks">The marks of the parent.</param>
    /// <param name="select">Selects the child's mark from one parent mark, or <c>null</c> when that side has none.</param>
    /// <returns>The child's marks that still contain a <c>true</c>, or <c>null</c> when the whole child is sensitive.</returns>
    private static List<JsonElement>? ChildMarks(List<JsonElement> marks, Func<JsonElement, JsonElement?> select)
    {
        var childMarks = new List<JsonElement>();
        foreach (var mark in marks)
        {
            if (select(mark) is not { } child)
            {
                continue;
            }

            if (child.ValueKind == JsonValueKind.True)
            {
                return null;
            }

            if (SensitiveStateMasker.HasTrueMark(child))
            {
                childMarks.Add(child);
            }
        }

        return childMarks;
    }
}
