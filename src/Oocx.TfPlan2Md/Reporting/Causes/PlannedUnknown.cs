using System.Text.Json;

namespace Oocx.TfPlan2Md.Reporting.Causes;

/// <summary>
/// Reads from <c>after_unknown</c> which values a plan knows only after apply.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
internal static class PlannedUnknown
{
    /// <summary>
    /// Counts the unknown values below an attribute path.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="path">The path: names and list positions. It ends early at anything else, such as an element of a set.</param>
    /// <returns>The number; 1 if the attribute is unknown as a whole.</returns>
    internal static int Count(ResourceChangeModel change, IReadOnlyList<object> path)
    {
        if (change.AfterUnknown is not JsonElement node)
        {
            return 0;
        }

        foreach (var segment in path)
        {
            if (node.ValueKind == JsonValueKind.True)
            {
                return 1;
            }

            if (segment is string name && node.ValueKind == JsonValueKind.Object)
            {
                if (!node.TryGetProperty(name, out node))
                {
                    return 0;
                }
            }
            else if (segment is int index && node.ValueKind == JsonValueKind.Array)
            {
                if (index < 0 || index >= node.GetArrayLength())
                {
                    return 0;
                }

                node = node[index];
            }
            else
            {
                break;
            }
        }

        return Count(node);
    }

    /// <summary>
    /// Tells whether a resource has a value that is known only after apply.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="attribute">The end of a reference, such as <c>identity[0].principal_id</c>; empty for the whole resource.</param>
    /// <returns><c>true</c> if at least one value below it is unknown.</returns>
    internal static bool Has(ResourceChangeModel change, IEnumerable<string> attribute)
    {
        var path = new List<object>();
        foreach (var segment in attribute)
        {
            var parts = segment.Split('[');
            path.Add(parts[0]);
            foreach (var key in parts.Skip(1))
            {
                // A position is followed; a key or a splat ends the path, so everything below its attribute counts.
                if (!int.TryParse(key.TrimEnd(']'), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var position))
                {
                    return Count(change, path) > 0;
                }

                path.Add(position);
            }
        }

        return Count(change, path) > 0;
    }

    /// <summary>
    /// Lists the attributes of a resource that are known only after apply.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The path of each unknown value.</returns>
    internal static IEnumerable<IReadOnlyList<object>> Paths(ResourceChangeModel change)
        => change.AfterUnknown is JsonElement { ValueKind: JsonValueKind.Object } marks ? Paths(marks, []) : [];

    /// <summary>
    /// Lists the marked values below a path.
    /// </summary>
    /// <param name="node">The part of <c>after_unknown</c> at the path.</param>
    /// <param name="path">The path.</param>
    /// <returns>The path of each mark.</returns>
    private static IEnumerable<IReadOnlyList<object>> Paths(JsonElement node, IReadOnlyList<object> path) => node.ValueKind switch
    {
        JsonValueKind.True => [path],
        JsonValueKind.Object => node.EnumerateObject().SelectMany(property => Paths(property.Value, [.. path, property.Name])),
        JsonValueKind.Array => node.EnumerateArray().SelectMany((item, index) => Paths(item, [.. path, index])),
        _ => [],
    };

    /// <summary>
    /// Counts the marks in a part of <c>after_unknown</c>.
    /// </summary>
    /// <param name="node">The part.</param>
    /// <returns>The number of values marked with <c>true</c>.</returns>
    private static int Count(JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.True => 1,
        JsonValueKind.Object => node.EnumerateObject().Sum(property => Count(property.Value)),
        JsonValueKind.Array => node.EnumerateArray().Sum(Count),
        _ => 0,
    };
}
