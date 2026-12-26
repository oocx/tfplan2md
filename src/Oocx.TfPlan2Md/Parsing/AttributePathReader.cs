using System.Text.Json;

namespace Oocx.TfPlan2Md.Parsing;

/// <summary>
/// Reads attribute paths, whose segments are names or indexes, from <c>replace_paths</c> and <c>relevant_attributes</c>.
/// Related features: docs/features/011-replacement-reasons-and-summaries/specification.md and
/// docs/features/122-terraform-1-15-support/specification.md.
/// </summary>
internal static class AttributePathReader
{
    /// <summary>The type name in the message for a path with an invalid text.</summary>
    private const string PathType = "System.Collections.Generic.IReadOnlyList`1[System.Object]";

    /// <summary>
    /// Reads the paths in <c>replace_paths</c>. Entries that are not arrays are ignored.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The paths, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static IReadOnlyList<IReadOnlyList<object>>? ReadPaths(ref JsonBindingReader reader)
    {
        if (reader.ReadOptionalElement() is not { } element)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("replace_paths must be an array of arrays.");
        }

        try
        {
            var paths = new List<IReadOnlyList<object>>();
            foreach (var path in element.EnumerateArray())
            {
                if (path.ValueKind == JsonValueKind.Array)
                {
                    paths.Add(ConvertPath(path));
                }
            }

            return paths;
        }
        catch (InvalidOperationException)
        {
            throw reader.CreateTypeException($"System.Collections.Generic.IReadOnlyList`1[{PathType}]");
        }
    }

    /// <summary>
    /// Reads the path of a relevant attribute.
    /// </summary>
    /// <param name="reader">The reader.</param>
    /// <returns>The path, or <c>null</c> for a JSON <c>null</c>.</returns>
    internal static IReadOnlyList<object>? ReadPath(ref JsonBindingReader reader)
    {
        if (reader.ReadOptionalElement() is not { } element)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("relevant_attributes[].attribute must be an array.");
        }

        try
        {
            return ConvertPath(element);
        }
        catch (InvalidOperationException)
        {
            throw reader.CreateTypeException(PathType);
        }
    }

    /// <summary>Converts the segments of one path.</summary>
    /// <param name="path">The array of segments.</param>
    /// <returns>The converted segments.</returns>
    private static List<object> ConvertPath(JsonElement path)
    {
        var segments = new List<object>();
        foreach (var segment in path.EnumerateArray())
        {
            segments.Add(ConvertSegment(segment));
        }

        return segments;
    }

    /// <summary>Converts a segment to a text, a number or a truth value.</summary>
    /// <param name="segment">The segment.</param>
    /// <returns>The value. A JSON <c>null</c> becomes an empty text, and an object or a list stays as it is, because it is no name.</returns>
    private static object ConvertSegment(JsonElement segment) => segment.ValueKind switch
    {
        JsonValueKind.String => segment.GetString()!,
        JsonValueKind.Number when segment.TryGetInt32(out var intValue) => intValue,
        JsonValueKind.Number when segment.TryGetInt64(out var longValue) => longValue,
        JsonValueKind.Number => segment.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => string.Empty,
        _ => segment,
    };
}
