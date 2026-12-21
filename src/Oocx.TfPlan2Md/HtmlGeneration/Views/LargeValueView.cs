using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Diff;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes the large values of a resource below its table: the full value, or for a change a line diff with removed and
/// added lines marked and the changed words of paired lines highlighted.
/// </summary>
/// <remarks>
/// JSON values are indented before they are shown or diffed, so a one-line policy document reads like the markdown
/// code block. Sensitive values are never large: their row shows <c>(sensitive)</c> in the table.
/// <para>
/// One structure serves both layouts (§3.5.1): unchanged lines are <c>&lt;span&gt;</c>s, and each run of changed
/// lines is a <c>&lt;span data-hunk&gt;</c> of <c>&lt;del&gt;</c> and <c>&lt;ins&gt;</c> lines. Inline, the lines
/// stack; side by side, the stylesheet lays each hunk out as a two-column grid, removed lines left and added lines
/// right. Nothing is written twice, which keeps R8. The value sits in a <c>&lt;dialog&gt;</c> that the stylesheet shows
/// in place while it is closed; the "Full view" button opens it as a modal dialog (<c>command="show-modal"</c>), so the
/// full view also needs no copy of the value and no script.
/// </para>
/// Related feature: docs/features/013 (large values with inline diff), docs/features/171-html-output/specification.md (§2.5).
/// </remarks>
internal static class LargeValueView
{
    /// <summary>The most lines a hover preview shows.</summary>
    internal const int PreviewLines = 6;

    /// <summary>The most characters (text elements) of one line that a hover preview shows.</summary>
    internal const int PreviewLineLength = 100;

    /// <summary>
    /// Writes one large value of a resource below its attribute table; the resource view leaves out the large rows a
    /// provider view shows itself.
    /// </summary>
    /// <param name="context">The report context, which knows the large rows and their ids.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The large attribute row.</param>
    internal static void Write(HtmlReportContext context, ResourceChangeModel change, AttributeChangeModel row)
    {
        var id = context.LargeValueId(row);
        Write(context.Writer, change, row, id, context.Ids.Create("lvd", id), context.LargePreviewId(row));
    }

    /// <summary>
    /// Writes one large value as a collapsible section.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The large attribute.</param>
    /// <param name="id">The section id, which the attribute table links to.</param>
    /// <param name="dialogId">The id of the dialog that holds the value.</param>
    /// <param name="previewId">The id of the hover preview that the attribute table's links show.</param>
    private static void Write(HtmlWriter html, ResourceChangeModel change, AttributeChangeModel row, string id, string dialogId, string previewId)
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
        html.Start("div");
        html.Start("button").Attribute("type", "button").Attribute("commandfor", dialogId).Attribute("command", "show-modal")
            .Text("⤢\u00A0Full view").End();
        html.Start("dialog").Attribute("id", dialogId).Attribute("aria-label", row.Name);
        html.Start("label").Void("input").Attribute("type", "checkbox").Text(" Wrap lines").End();
        html.Start("button").Attribute("type", "button").Attribute("commandfor", dialogId).Attribute("command", "close")
            .Text("✕\u00A0Close").End();
        html.Start("pre").Start("code");
        DiffLinesView.Write(html, lines);
        html.End().End();
        html.End();
        html.End();
        html.End();
        WritePreview(html, row.Name, lines, oneSided, changedLines, previewId);
    }

    /// <summary>
    /// Writes the hover preview of a large value: its first lines, or for a change its first changed lines, each cut
    /// to <see cref="PreviewLineLength"/>. The preview is the only extra copy of a large value, and it is bounded: at
    /// most <see cref="PreviewLines"/> short lines, whatever the size of the value (R8). The full value stays in the
    /// section and its dialog.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="name">The attribute name.</param>
    /// <param name="lines">The diff lines.</param>
    /// <param name="oneSided">Whether the value has only one side.</param>
    /// <param name="changedLines">The number of changed lines.</param>
    /// <param name="previewId">The preview's id.</param>
    private static void WritePreview(HtmlWriter html, string name, List<DiffLine> lines, bool oneSided, int changedLines, string previewId)
    {
        // A value without changed lines (unchanged, or equal once JSON is indented) previews its first lines.
        var showChanges = !oneSided && changedLines > 0;
        var shown = (showChanges ? lines.Where(line => line.Change != LineChange.Unchanged) : lines).Take(PreviewLines).ToList();
        var total = showChanges ? changedLines : lines.Count;
        html.Start("div", "value-popover").Attribute("popover", "hint").Attribute("id", previewId).Attribute("role", "tooltip")
            .Attribute("aria-label", "Preview of " + name);
        html.Start("p").Start("strong").Text(name).End().Text(" — ")
            .Text(showChanges ? $"first changed lines, {Lines(total)} changed" : $"first lines of {Lines(total)}").End();
        html.Start("pre").Start("code");
        foreach (var line in shown)
        {
            var text = Clip(line.Text);
            switch (line.Change)
            {
                case LineChange.Removed:
                    html.Start("del").Text("- " + text + "\n").End();
                    break;
                case LineChange.Added:
                    html.Start("ins").Text("+ " + text + "\n").End();
                    break;
                default:
                    html.Start("span").Text(text + "\n").End();
                    break;
            }
        }

        html.End().End();
        if (total > shown.Count)
        {
            html.Element("p", $"… {Lines(total - shown.Count)} more; follow the link for the full value.");
        }

        html.End();
    }

    /// <summary>
    /// Cuts a line to <see cref="PreviewLineLength"/> text elements, so no character is split.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The line, or its start and <c>…</c>.</returns>
    private static string Clip(string line)
    {
        var info = new System.Globalization.StringInfo(line);
        return info.LengthInTextElements <= PreviewLineLength ? line : info.SubstringByTextElements(0, PreviewLineLength) + "…";
    }

    /// <summary>
    /// Formats a line count.
    /// </summary>
    /// <param name="count">The count.</param>
    /// <returns>"1 line" or "N lines".</returns>
    private static string Lines(int count) => count == 1 ? "1 line" : HtmlWriterExtensions.Number(count) + " lines";

    /// <summary>
    /// Splits a value into lines, indenting JSON first.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The lines, or none for an empty value.</returns>
    private static string[] SplitLines(string? value)
        => string.IsNullOrEmpty(value)
            ? []
            : JsonText.Normalize(value).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
}
