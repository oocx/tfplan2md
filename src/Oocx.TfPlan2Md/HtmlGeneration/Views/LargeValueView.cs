using System.Globalization;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Diff;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the large values of a resource below its table: the full value, or for a change a line diff with removed and
/// added lines marked.
/// </summary>
/// <remarks>
/// JSON values are indented before they are shown or diffed, so a one-line policy document reads like the markdown
/// code block. Sensitive values are never large: their row shows <c>(sensitive)</c> in the table.
/// Related feature: docs/features/013 (large values with inline diff), docs/features/171-html-output/specification.md
/// (§2.5: side-by-side layout and the full-value dialog come with alpha.2).
/// </remarks>
internal static class LargeValueView
{
    /// <summary>
    /// Returns the id of a large value's element.
    /// </summary>
    /// <param name="resourceId">The id of the resource's article.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The large attribute row.</param>
    /// <returns>The id.</returns>
    internal static string Id(string resourceId, ResourceChangeModel change, AttributeChangeModel row)
        => resourceId + "-lv" + LargeRows(change).IndexOf(row).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Writes every large value of a resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="resourceId">The id of the resource's article.</param>
    internal static void WriteAll(HtmlWriter html, ResourceChangeModel change, string resourceId)
    {
        var rows = LargeRows(change);
        for (var index = 0; index < rows.Count; index++)
        {
            Write(html, change, rows[index], resourceId + "-lv" + index.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Returns the large rows of a resource in display order.
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The rows.</returns>
    private static List<AttributeChangeModel> LargeRows(ResourceChangeModel change)
        => change.AttributeChanges.Concat(change.MergedInlineAttributeChanges).Concat(change.SecondaryAttributeChanges)
            .Where(row => row.IsLarge && !row.IsSensitive)
            .ToList();

    /// <summary>
    /// Writes one large value.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The large attribute row.</param>
    /// <param name="id">The element id.</param>
    private static void Write(HtmlWriter html, ResourceChangeModel change, AttributeChangeModel row, string id)
    {
        var before = SplitLines(row.Before);
        var after = SplitLines(row.After);
        var oneSided = change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget
            || before.Length == 0 || after.Length == 0;
        var shown = after.Length > 0 && change.Action is not (TerraformActions.Delete or TerraformActions.Forget) ? after : before;
        var lines = oneSided
            ? shown.Select(line => new DiffLine(LineChange.Unchanged, line)).ToList()
            : LineDiff.Compute(before, after);
        var changedLines = lines.Count(line => line.Change != LineChange.Unchanged);

        html.Start("details", "large-value").Attribute("id", id);
        html.Start("summary").Text(row.Name).Text(" — ").Count(lines.Count).Text(lines.Count == 1 ? " line" : " lines");
        if (!oneSided)
        {
            html.Text(", ").Count(changedLines).Text(changedLines == 1 ? " change" : " changes");
        }

        html.End();
        html.Start("pre").Start("code");
        foreach (var line in lines)
        {
            WriteLine(html, line);
        }

        html.End().End();
        html.End();
    }

    /// <summary>
    /// Writes one line, inside <c>&lt;del&gt;</c> or <c>&lt;ins&gt;</c> when it changed.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="line">The line.</param>
    private static void WriteLine(HtmlWriter html, DiffLine line)
    {
        var element = line.Change switch
        {
            LineChange.Removed => "del",
            LineChange.Added => "ins",
            _ => "span",
        };
        html.Start(element).Text(line.Text).End().Text("\n");
    }

    /// <summary>
    /// Splits a value into lines after indenting JSON.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The lines, none for no value.</returns>
    private static string[] SplitLines(string? value)
        => string.IsNullOrEmpty(value)
            ? []
            : JsonText.Normalize(value).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
}
