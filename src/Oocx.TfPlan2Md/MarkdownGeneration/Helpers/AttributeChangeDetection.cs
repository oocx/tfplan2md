using System;
using System.Text.Json;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Helpers;

/// <summary>
/// Change detection for attribute changes whose displayed values may be masked. Custom views that move changed
/// attributes from a single-sided section (header lines, tag badges) to the two-sided attribute table use it, so a
/// changed sensitive attribute moves too.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
internal static class AttributeChangeDetection
{
    /// <summary>
    /// Checks whether an attribute differs between the before and after state. A masked attribute shows
    /// <c>(sensitive)</c> on both sides, so its raw values decide; a changed sensitive attribute is still a change, and
    /// views that move changed attributes to the two-sided attribute table move it there as a masked change row
    /// (docs/issues/167-rendering-fixes/analysis.md, scope D, code review round 4).
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <param name="attribute">An attribute change of <paramref name="change"/>.</param>
    /// <returns><c>true</c> when the attribute changed.</returns>
    internal static bool IsChanged(ResourceChangeModel change, AttributeChangeModel attribute)
        => attribute.IsSensitive
            ? !string.Equals(RawText(change.BeforeJson, attribute.Name), RawText(change.AfterJson, attribute.Name), StringComparison.Ordinal)
            : !string.Equals(attribute.Before, attribute.After, StringComparison.Ordinal);

    /// <summary>
    /// Returns the raw JSON text of an attribute path, for comparison only: a top-level attribute or a map entry
    /// (<c>tags.owner</c>) exactly, any deeper path by its top-level attribute.
    /// </summary>
    /// <param name="state">The before or after state.</param>
    /// <param name="path">The flattened attribute path.</param>
    /// <returns>The raw text, or <c>null</c> when absent.</returns>
    private static string? RawText(object? state, string path)
    {
        if (state is not JsonElement { ValueKind: JsonValueKind.Object } element)
        {
            return null;
        }

        if (element.TryGetProperty(path, out var exact))
        {
            return exact.GetRawText();
        }

        var rootEnd = path.IndexOfAny(['.', '[']);
        if (rootEnd <= 0 || !element.TryGetProperty(path[..rootEnd], out var root))
        {
            return null;
        }

        return path[rootEnd] == '.'
            && root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty(path[(rootEnd + 1)..], out var entry)
                ? entry.GetRawText()
                : root.GetRawText();
    }
}
