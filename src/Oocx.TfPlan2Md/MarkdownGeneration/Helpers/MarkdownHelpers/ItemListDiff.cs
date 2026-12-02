using System.Collections.Generic;
using System.Linq;

namespace Oocx.TfPlan2Md.MarkdownGeneration;

/// <summary>
/// Per-item before/after diff lines for table cells that hold lists of items.
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11, cells).
/// </summary>
internal static partial class MarkdownHelpers
{
    private const string RemovedItemStyle = "background-color: #fff5f5; border-left: 3px solid #d73a49; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;";
    private const string AddedItemStyle = "background-color: #f0fff4; border-left: 3px solid #28a745; color: #24292e; display: inline-block; padding-left: 8px; margin-left: 0;";

    /// <summary>
    /// Formats a changed list cell: one line per before item prefixed with <c>-</c>, then one line per after item
    /// prefixed with <c>+</c>. Unlike <see cref="FormatDiff"/>, which prefixes only the first line of multi-line text,
    /// every item gets its own prefix. Simple diff writes each item as inline code; inline diff colours each line.
    /// </summary>
    /// <param name="before">The before items as plain text.</param>
    /// <param name="after">The after items as plain text.</param>
    /// <param name="format">The target's diff format.</param>
    /// <returns>The cell content, or an empty string when both lists are empty.</returns>
    public static string FormatItemListDiff(IReadOnlyList<string> before, IReadOnlyList<string> after, LargeValueFormat format)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        if (before.Count == 0 && after.Count == 0)
        {
            return string.Empty;
        }

        if (format == LargeValueFormat.SimpleDiff)
        {
            var lines = before.Select(item => $"- {FormatCodeTable(item)}")
                .Concat(after.Select(item => $"+ {FormatCodeTable(item)}"));
            return string.Join("<br>", lines);
        }

        var styled = before.Select(item => StyledItem(item, removed: true))
            .Concat(after.Select(item => StyledItem(item, removed: false)));
        return WrapInlineDiffCode(string.Join("<br>", styled));
    }

    private static string StyledItem(string item, bool removed)
        => $"<span style=\"{(removed ? RemovedItemStyle : AddedItemStyle)}\">{(removed ? "- " : "+ ")}{HtmlEncode(item)}</span>";
}
