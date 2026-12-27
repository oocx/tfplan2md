using System.Text.Json;
using Oocx.TfPlan2Md.Reporting.Masking;

namespace Oocx.TfPlan2Md.Reporting.SameChanges;

/// <summary>
/// Compares the raw states of a resource with its rows, so that a change without a row is not overlooked.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Reads JSON of every kind; most of the coupling is System.Text.Json and its enumerators.")]
internal static class ChangesWithoutRow
{
    /// <summary>
    /// Finds the attributes that change although the report has no row for them, for example an empty block that
    /// appears. Azure IDs that differ only in letter case are no change here, as in the rest of the report.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <param name="rows">Its changed rows.</param>
    /// <returns>One change per attribute.</returns>
    internal static IEnumerable<ComparedChange> Of(ResourceChangeModel change, List<AttributeChangeModel> rows)
    {
        var states = new[] { change.BeforeJson, change.AfterJson, change.AfterUnknown, change.BeforeSensitive, change.AfterSensitive };
        var listed = rows.Select(row => row.Name).Concat(change.SuppressedChanges).Select(TopLevelName).ToHashSet(StringComparer.Ordinal);
        foreach (var name in states.SelectMany(PropertyNames).Distinct(StringComparer.Ordinal))
        {
            var values = states.Select(state => Property(state, name)).ToList();
            var hasRow = listed.Contains(name);
            var (before, after) = hasRow ? (EmptyParts(values[0]), EmptyParts(values[1])) : (Text(values[0]), Text(values[1]));
            var (beforeMark, afterMark) = (HasMark(values[3]), HasMark(values[4]));
            var isUnknown = !hasRow && HasMark(values[2]);
            if (!isUnknown && before == after && (hasRow || beforeMark == afterMark))
            {
                continue;
            }

            // A hidden value is not compared, and its attribute is not named, because its card does not show it either.
            var isHidden = beforeMark || afterMark;
            yield return new ComparedChange(
                isHidden || isUnknown ? null : string.Join(ComparedChanges.Separator, name, before, after),
                null,
                isHidden ? "A change that its table does not show" : $"{name}: a change that its table does not show")
            {
                IsDetail = hasRow,
            };
        }
    }

    /// <summary>
    /// Lists where a value holds an empty list or an empty block. No row shows them.
    /// </summary>
    /// <param name="value">The value of an attribute.</param>
    /// <returns>The sorted paths without list positions, as one text.</returns>
    private static string EmptyParts(JsonElement? value)
    {
        var paths = new List<string>();
        if (value is { } json)
        {
            AddEmptyParts(json, string.Empty, paths);
        }

        paths.Sort(StringComparer.Ordinal);
        return string.Join(ComparedChanges.Separator, paths);
    }

    /// <summary>
    /// Adds the paths of the empty lists and blocks below a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="path">Its path.</param>
    /// <param name="paths">The paths found.</param>
    private static void AddEmptyParts(JsonElement value, string path, List<string> paths)
    {
        var isEmpty = true;
        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                isEmpty = false;
                AddEmptyParts(property.Value, path + "." + property.Name, paths);
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                isEmpty = false;
                AddEmptyParts(item, path + "[]", paths);
            }
        }
        else
        {
            return;
        }

        if (isEmpty)
        {
            paths.Add(path + (value.ValueKind == JsonValueKind.Array ? "[]" : "{}"));
        }
    }

    /// <summary>
    /// Returns the first name of a row name such as <c>rule["a"].port</c>.
    /// </summary>
    /// <param name="path">The row name.</param>
    /// <returns>The name of the attribute.</returns>
    private static string TopLevelName(string path)
    {
        var end = path.AsSpan().IndexOfAny('.', '[');
        return end < 0 ? path : path[..end];
    }

    /// <summary>
    /// Returns the attribute names of a state.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The names, or none if it is no object.</returns>
    private static IEnumerable<string> PropertyNames(object? state)
        => state is JsonElement { ValueKind: JsonValueKind.Object } json ? json.EnumerateObject().Select(property => property.Name) : [];

    /// <summary>
    /// Returns an attribute of a state or of its marks. A mark on the whole resource counts for each attribute.
    /// </summary>
    /// <param name="state">The state or the marks.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The value, or <c>null</c>.</returns>
    private static JsonElement? Property(object? state, string name) => state switch
    {
        JsonElement { ValueKind: JsonValueKind.Object } json when json.TryGetProperty(name, out var value) => value,
        JsonElement { ValueKind: JsonValueKind.True } mark => mark,
        _ => null,
    };

    /// <summary>
    /// Tells whether marks contain at least one <c>true</c>.
    /// </summary>
    /// <param name="marks">The marks of an attribute.</param>
    /// <returns><c>true</c> if a value is marked.</returns>
    private static bool HasMark(JsonElement? marks) => marks is { } value && SensitiveStateMasker.HasTrueMark(value);

    /// <summary>
    /// Returns the JSON text of a value; a missing value and <c>null</c> are the same.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    private static string Text(JsonElement? value) => value is { ValueKind: not JsonValueKind.Undefined } json ? json.GetRawText() : "null";
}
