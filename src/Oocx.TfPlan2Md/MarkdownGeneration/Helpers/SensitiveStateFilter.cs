using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Removes the parts of a Terraform state that are marked sensitive, so code that only displays context (summary lines,
/// tag badges, provider summaries, AzApi metadata) can read the state without its own sensitivity handling.
/// </summary>
/// <remarks>
/// A value counts as sensitive when the <c>before_sensitive</c> or the <c>after_sensitive</c> structure marks it or one of
/// its ancestors with <c>true</c>, the same either-side rule the attribute tables use. Removed object properties disappear,
/// removed array elements are dropped, and a fully sensitive state becomes <c>null</c>, so readers see "no value" rather
/// than a placeholder they might format as a real value.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (D4, D5).
/// </remarks>
internal static class SensitiveStateFilter
{
    /// <summary>
    /// Returns <paramref name="state"/> without the values marked sensitive on either side.
    /// </summary>
    /// <param name="state">The before or after state, normally a <see cref="JsonElement"/>.</param>
    /// <param name="beforeSensitive">The <c>before_sensitive</c> structure.</param>
    /// <param name="afterSensitive">The <c>after_sensitive</c> structure.</param>
    /// <returns>The filtered state, the unchanged state when nothing is marked, or <c>null</c> when the whole state is sensitive.</returns>
    internal static object? RemoveSensitive(object? state, object? beforeSensitive, object? afterSensitive)
    {
        if (state is not JsonElement element)
        {
            return state;
        }

        var marks = new[] { beforeSensitive, afterSensitive }
            .OfType<JsonElement>()
            .Where(HasTrueMark)
            .ToList();
        if (marks.Count == 0)
        {
            return state;
        }

        if (marks.Exists(mark => mark.ValueKind == JsonValueKind.True))
        {
            return null;
        }

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            Write(writer, element, marks);
        }

        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    /// <summary>
    /// Writes <paramref name="value"/> while skipping every child whose mark on either side is <c>true</c>.
    /// </summary>
    /// <param name="writer">The JSON writer.</param>
    /// <param name="value">The state value at this level.</param>
    /// <param name="marks">The sensitivity structures at this level that still contain a <c>true</c> mark.</param>
    private static void Write(Utf8JsonWriter writer, JsonElement value, List<JsonElement> marks)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in value.EnumerateObject())
                {
                    var childMarks = ChildMarks(marks, mark => mark.ValueKind == JsonValueKind.Object && mark.TryGetProperty(property.Name, out var child) ? child : null);
                    if (childMarks is null)
                    {
                        continue;
                    }

                    writer.WritePropertyName(property.Name);
                    Write(writer, property.Value, childMarks);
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
                    if (childMarks is not null)
                    {
                        Write(writer, item, childMarks);
                    }
                }

                writer.WriteEndArray();
                break;
            default:
                value.WriteTo(writer);
                break;
        }
    }

    /// <summary>
    /// Resolves the marks of one child, or returns <c>null</c> when a mark makes the whole child sensitive.
    /// </summary>
    /// <param name="marks">The marks of the parent.</param>
    /// <param name="select">Selects the child's mark from one parent mark, or <c>null</c> when that side has none.</param>
    /// <returns>The child's marks that still contain a <c>true</c>, or <c>null</c> when the child must be removed.</returns>
    private static List<JsonElement>? ChildMarks(List<JsonElement> marks, System.Func<JsonElement, JsonElement?> select)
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

            if (HasTrueMark(child))
            {
                childMarks.Add(child);
            }
        }

        return childMarks;
    }

    /// <summary>
    /// Checks whether a sensitivity structure contains a <c>true</c> mark anywhere.
    /// </summary>
    /// <param name="mark">The sensitivity structure.</param>
    /// <returns><c>true</c> when at least one value is marked sensitive.</returns>
    internal static bool HasTrueMark(JsonElement mark) => mark.ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.Object => mark.EnumerateObject().Any(property => HasTrueMark(property.Value)),
        JsonValueKind.Array => mark.EnumerateArray().Any(HasTrueMark),
        _ => false
    };
}
