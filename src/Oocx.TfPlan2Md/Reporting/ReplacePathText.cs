using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Oocx.TfPlan2Md.Reporting;

/// <summary>
/// Turns the paths of attributes that force a replacement (<c>replace_paths</c>) into text.
/// </summary>
/// <remarks>Related feature: docs/features/011-replacement-reasons-and-summaries/specification.md.</remarks>
internal static class ReplacePathText
{
    /// <summary>
    /// Cuts a replace path before a segment that can hold a value of the resource: a key below a sensitive attribute, or an
    /// object that selects an element of a set.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="path">The path segments.</param>
    /// <returns>The segments that may be shown. The name of the attribute itself is no secret.</returns>
    internal static IReadOnlyList<object> Visible(ResourceChangeModel change, IReadOnlyList<object> path)
    {
        var length = path.TakeWhile(segment => segment is not JsonElement { ValueKind: JsonValueKind.Object or JsonValueKind.Array }).Count();
        if (!change.ShowSensitive)
        {
            length = Math.Min(length, Math.Min(UnmarkedLength(change.BeforeSensitive, path), UnmarkedLength(change.AfterSensitive, path)));
        }

        return length == path.Count ? path : [.. path.Take(length)];
    }

    /// <summary>
    /// Returns how many segments of a path lead to the first sensitive value on it, at least the attribute.
    /// </summary>
    /// <param name="marks">The <c>before_sensitive</c> or <c>after_sensitive</c> tree.</param>
    /// <param name="path">The path segments.</param>
    /// <returns>The number of segments; all of them when none is sensitive.</returns>
    private static int UnmarkedLength(object? marks, IReadOnlyList<object> path)
    {
        var node = marks as JsonElement?;
        for (var index = 0; index < path.Count; index++)
        {
            switch (node)
            {
                case { ValueKind: JsonValueKind.True }:
                    return Math.Max(index, 1);
                case { ValueKind: JsonValueKind.Object } map when path[index] is string name && map.TryGetProperty(name, out var member):
                    node = member;
                    break;
                case { ValueKind: JsonValueKind.Array } list when path[index] is int position && position >= 0 && position < list.GetArrayLength():
                    node = list[position];
                    break;
                default:
                    return path.Count;
            }
        }

        return path.Count;
    }

    /// <summary>
    /// Formats a Terraform replace path such as <c>["network_rule", 0, "name"]</c> as <c>network_rule[0].name</c>.
    /// </summary>
    /// <param name="path">The path segments.</param>
    /// <returns>The attribute path.</returns>
    internal static string Format(IReadOnlyList<object> path)
    {
        var text = new StringBuilder();
        foreach (var segment in path)
        {
            var value = segment is JsonElement element ? element : default;
            if (segment is int or long || value.ValueKind == JsonValueKind.Number)
            {
                text.Append('[').Append(segment is JsonElement number ? number.GetRawText() : Convert.ToString(segment, CultureInfo.InvariantCulture)).Append(']');
                continue;
            }

            var name = value.ValueKind == JsonValueKind.String ? value.GetString() : Convert.ToString(segment, CultureInfo.InvariantCulture);
            text.Append(text.Length == 0 ? string.Empty : ".").Append(name);
        }

        return text.ToString();
    }
}
