using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.MarkdownGeneration.Summaries;

/// <summary>
/// Names of the changed-attribute summary entries of a resource with name-matched lists (G10).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 8).
/// </summary>
internal static class NamedElementSummaryNames
{
    /// <summary>
    /// Returns the entry names for the HTML summary line. Without name-matched lists, every row by its name, as before: attributes by path, elements as
    /// <c>{marker} {list} &lt;code&gt;{name}&lt;/code&gt;</c>.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The names in display order.</returns>
    internal static List<string> ForHtml(ResourceChangeModel change)
        => change.NamedElements.Count == 0
            ? change.AttributeChanges.Select(a => a.Name).ToList()
            : Entries(change)
            .Select(entry => entry.Node is { } node
                ? $"{node.Marker}{MarkdownHelpers.NonBreakingSpace}{HtmlEncoder.Default.Encode(node.Element.ListName)} {MarkdownHelpers.FormatCodeSummary(node.Element.Name)}"
                : entry.Row!.Name)
            .ToList();

    /// <summary>
    /// Returns the entry names for Markdown text summaries. Without name-matched lists, every row by its escaped name: attributes and elements by their (keyed) path.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The escaped names in display order.</returns>
    internal static List<string> ForText(ResourceChangeModel change)
        => change.NamedElements.Count == 0
            ? change.AttributeChanges.Select(a => MarkdownHelpers.EscapeMarkdown(a.Name)).ToList()
            : Entries(change)
            .Select(entry => MarkdownHelpers.EscapeAttributePath(entry.Node is { } node ? node.Element.Path : entry.Row!.Name))
            .ToList();

    /// <summary>
    /// Builds the changed-attributes summary of an update, for example <c>2 🔧 attr1, attr2, +N more</c>.
    /// </summary>
    /// <param name="model">The resource change.</param>
    /// <returns>The summary, or empty when the resource is not updated or nothing changed.</returns>
    internal static string BuildChangedAttributesSummary(ResourceChangeModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (!string.Equals(model.Action, "update", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return FormatSummary(ForHtml(model));
    }

    /// <summary>
    /// Formats summary entry names as <c>N 🔧 a, b, c, +M more</c>, shared by providers that build their own entries
    /// so every changed-attributes summary keeps the same shape and three-entry cap.
    /// </summary>
    /// <param name="names">The entry names in display order.</param>
    /// <returns>The summary, or empty when there are no names.</returns>
    internal static string FormatSummary(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (names.Count == 0)
        {
            return string.Empty;
        }

        var displayedNames = names.Take(3).ToList();
        var remaining = names.Count - displayedNames.Count;

        var nameList = string.Join(", ", displayedNames);
        if (remaining > 0)
        {
            nameList += $", +{remaining} more";
        }

        return $"{names.Count}{MarkdownHelpers.NonBreakingSpace}🔧{MarkdownHelpers.NonBreakingSpace}{nameList}";
    }

    /// <summary>
    /// Builds the named-element tree for <paramref name="change"/> (without unchanged items) and returns summary entries.
    /// </summary>
    /// <param name="change">The resource change.</param>
    /// <returns>The changed summary entries in display order.</returns>
    private static IReadOnlyList<NamedSummaryEntry> Entries(ResourceChangeModel change)
        => NamedElementTree.Build(change, includeUnchanged: false).ChangedEntries();
}
