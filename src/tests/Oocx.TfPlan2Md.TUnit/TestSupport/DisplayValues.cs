using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;

namespace Oocx.TfPlan2Md.Tests.TestSupport;

/// <summary>
/// Converts between display values and the markdown cell text that tests compare.
/// </summary>
internal static class DisplayValues
{
    /// <summary>
    /// Creates a display value from text with code spans, such as <c>`👤 Jane` (id)</c>.
    /// </summary>
    /// <param name="text">The text, or <c>null</c>.</param>
    /// <returns>The value; <c>null</c> for no text.</returns>
    internal static DisplayValue? Of(string? text)
        => text is null
            ? null
            : new DisplayValue(text.Split('`')
                .Select((part, index) => (index % 2 == 1 ? DisplayPart.Code(part) : DisplayPart.Plain(part)) with { IsVerbatimInMarkdown = true })
                .Where(part => part.Text.Length > 0)
                .ToList());

    /// <summary>
    /// Writes a value as the markdown report does in a table cell.
    /// </summary>
    /// <param name="value">The value, or <c>null</c>.</param>
    /// <param name="identity">The identity services whose markers the text gets, or <c>null</c> for no markers.</param>
    /// <returns>The cell text; <c>null</c> for no value.</returns>
    internal static string? ToCell(this DisplayValue? value, IdentityServices? identity = null)
        => value is null ? null : DisplayValueMarkdown.TableCell(value, identity?.Markers);
}
