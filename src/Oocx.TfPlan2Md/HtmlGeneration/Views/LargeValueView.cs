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
    /// <summary>
    /// Writes every large value of a resource.
    /// </summary>
    /// <param name="context">The report context, which knows the large rows and their ids.</param>
    /// <param name="change">The resource.</param>
    internal static void WriteAll(HtmlReportContext context, ResourceChangeModel change)
    {
        foreach (var row in context.LargeRows(change))
        {
            var id = context.LargeValueId(row);
            Write(context.Writer, change, row, id, context.Ids.Create("lvd", id));
        }
    }

    /// <summary>
    /// Writes one large value as a collapsible section.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="change">The resource.</param>
    /// <param name="row">The large attribute.</param>
    /// <param name="id">The section id, which the attribute table links to.</param>
    /// <param name="dialogId">The id of the dialog that holds the value.</param>
    private static void Write(HtmlWriter html, ResourceChangeModel change, AttributeChangeModel row, string id, string dialogId)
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
        html.Start("button").Attribute("type", "button").Attribute("commandfor", dialogId).Attribute("command", "close")
            .Text("✕\u00A0Close").End();
        html.Start("pre").Start("code");
        DiffLinesView.Write(html, lines);
        html.End().End();
        html.End();
        html.End();
        html.End();
    }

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
