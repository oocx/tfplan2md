using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Providers.AzureRM.Traffic;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Collections;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Html;

/// <summary>
/// Shows which traffic the rules of a network security group allow, before and after the change.
/// </summary>
/// <remarks>
/// The matrices are in the card of the group. If the group does not change and has no card, they are in the card of its
/// first changed rule.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 6).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Joins the traffic model with the popovers of the report (docs/features/171-html-output/).")]
internal static class TrafficMatrixView
{
    /// <summary>
    /// Adds the matrices to the view of a resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="plans">The security groups of the plan.</param>
    /// <param name="change">The resource.</param>
    /// <returns>The writer, or <c>null</c> if the card has no matrix.</returns>
    internal static Action<HtmlReportContext>? Prepare(HtmlReportContext context, TrafficPlans plans, ResourceChangeModel change)
        => context.Insights.Options.TrafficMatrix && plans.GroupOf(context.Model, change) is { } group ? report => Write(report, group, ReferenceEquals(group.Resource, change)) : null;

    /// <summary>
    /// Writes the matrices and what they leave out.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="group">The security group.</param>
    /// <param name="isOwnCard">Whether they are in the card of the group.</param>
    private static void Write(HtmlReportContext context, SecurityGroup group, bool isOwnCard)
    {
        if (!isOwnCard)
        {
            context.Writer.Start("p").Text("Traffic of ").Element("code", group.Resource.Address).Text(", which has no card of its own:").End();
        }

        var remarks = new RemarksView(context.Writer);
        if (group.Inbound.IsTooLarge || group.Outbound.IsTooLarge)
        {
            remarks.Next().Text("This security group has too many rules for all checks. There may be ports that this plan opens to the Internet, and rules that never take effect, without a note.");
        }

        if (TrafficMatrix.Create(group.Inbound) is not { } inbound || TrafficMatrix.Create(group.Outbound) is not { } outbound)
        {
            remarks.Next().Text($"A traffic matrix for these rules needs more than {TrafficMatrix.Lines} rows, {TrafficMatrix.Lines} columns or {TrafficMatrix.Tables} tables per direction, so only the rules are shown.");
            remarks.End();
            return;
        }

        if (inbound.Count + outbound.Count == 0)
        {
            return;
        }

        var popovers = new TrafficPopovers(context);
        inbound.ForEach(matrix => WriteMatrix(context.Writer, context.Values.Addresses, popovers, group.Inbound, matrix));
        outbound.ForEach(matrix => WriteMatrix(context.Writer, context.Values.Addresses, popovers, group.Outbound, matrix));
        remarks.Next().Text("Routes, other security groups and rules outside this plan can change the result.");
        if (LeavesOut(group.Inbound, inbound) || LeavesOut(group.Outbound, outbound))
        {
            remarks.Next().Text("No rule of this group names the protocols, ports and own addresses that are not shown. The default rules of Azure decide them.");
        }

        if (inbound.Exists(IsUncertain) || outbound.Exists(IsUncertain))
        {
            remarks.Next().Text("“Not certain” means that the plan does not show whether a rule applies. Select the result to see the rule and the reason.");
        }

        if (HasOpenEnd(group.Inbound, inbound) || HasOpenEnd(group.Outbound, outbound))
        {
            remarks.Next().Code("0.0.0.0/0").Text(" may not include IPv6 addresses, so the results are only for IPv4.");
        }

        if (group.AllPossibleChildren() is { Count: > 0 } possible)
        {
            remarks.WriteNames(string.Empty, possible.ConvertAll(rule => rule.Address), " may belong to this security group. The plan does not say it, so the results that depend on it are not certain.");
        }

        remarks.End();

        static bool IsUncertain(TrafficMatrix matrix) => matrix.Cells.Exists(cell => cell is { Before: { Allowed: null } } or { After: { Allowed: null } });
    }

    /// <summary>
    /// Tells whether the matrices leave out traffic that no rule of the group names.
    /// </summary>
    /// <param name="traffic">The direction.</param>
    /// <param name="matrices">Its matrices.</param>
    /// <returns><c>true</c> if they do.</returns>
    private static bool LeavesOut(TrafficDirection traffic, CompactList<TrafficMatrix> matrices)
    {
        var targets = 0;
        var leavesOut = false;
        foreach (var matrix in matrices)
        {
            var kinds = 0;
            matrix.Columns.ForEach(column => kinds += column.Count);
            leavesOut = leavesOut || kinds < traffic.Kinds.Count;
            targets += matrix.Own.Count;
        }

        return leavesOut || (targets > 0 && targets < traffic.Own.Count);
    }

    /// <summary>
    /// Tells whether the results depend on the question whether <c>0.0.0.0/0</c> includes IPv6 addresses.
    /// </summary>
    /// <param name="traffic">The direction.</param>
    /// <param name="matrices">The matrices of the direction.</param>
    /// <returns><c>true</c> if they do.</returns>
    private static bool HasOpenEnd(TrafficDirection traffic, CompactList<TrafficMatrix> matrices)
        => matrices.Count > 0 && !traffic.HasIpv6 && traffic.Names(range => range.Length == 0);

    /// <summary>
    /// Writes a matrix.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="names">The names of networks and addresses.</param>
    /// <param name="popovers">The popovers with the rules.</param>
    /// <param name="traffic">The direction.</param>
    /// <param name="matrix">The matrix.</param>
    private static void WriteMatrix(HtmlWriter html, AddressNames names, TrafficPopovers popovers, TrafficDirection traffic, TrafficMatrix matrix)
    {
        html.Start("div", "traffic-matrix").Start("table").Start("caption").Text(traffic.IsInbound ? "Inbound traffic" : "Outbound traffic");
        if (matrix.Own.Count > 1 || matrix.Own[0] is not { Kind: SliceKind.VirtualNetwork, IsRest: false })
        {
            html.Text(traffic.IsInbound ? " to " : " from ");
            TrafficHeaders.WriteAddresses(html, names, matrix.Own, isOwn: true);
        }

        html.Text(traffic.After is null ? ", before the security group is destroyed" : string.Empty).End();
        html.Start("thead").Start("tr").Start("th").Attribute("scope", "col").Text(traffic.IsInbound ? "From" : "To").End();
        foreach (var column in matrix.Columns)
        {
            html.Start("th").Attribute("scope", "col");
            TrafficHeaders.WriteKinds(html, column, traffic.Kinds);
            html.End();
        }

        html.End().End().Start("tbody");
        for (var row = 0; row < matrix.Rows.Count; row++)
        {
            html.Start("tr").Start("th").Attribute("scope", "row");
            TrafficHeaders.WriteAddresses(html, names, matrix.Rows[row], isOwn: false);
            html.End();
            var column = 0;
            while (column < matrix.Columns.Count)
            {
                // Neighbours with the same result, rules and reasons are one cell.
                var first = column++;
                var shown = Cell(row, first);
                while (column < matrix.Columns.Count && Cell(row, column).AsSpan().SequenceEqual(shown))
                {
                    column++;
                }

                WriteCell(html, shown, column - first);
            }

            html.End();
        }

        html.End().End().End();

        string[] Cell(int row, int column)
        {
            var cell = matrix.Cells[(row * matrix.Columns.Count) + column];
            return Texts(cell, popovers.IdOf(traffic, cell, matrix.Own[0], matrix.Rows[row][0], matrix.Columns[column][0]));
        }
    }

    /// <summary>
    /// Returns what the cell of a result contains.
    /// </summary>
    /// <param name="cell">The result.</param>
    /// <param name="popover">The ID of the popover with the rules.</param>
    /// <returns>The ID, the kind of the change or an empty text, the result, and the rules.</returns>
    private static string[] Texts(TrafficCell cell, string popover)
    {
        var result = (cell.After ?? cell.Before)!;
        if (cell.IsChanged)
        {
            return [popover, result.Allowed switch { true => "open", false => "close", null => "unsure" }, $"{Word(cell.Before!)} → {Word(result)}", (result.Allowed is null ? string.Empty : "now ") + Rule(result)];
        }

        var before = cell.Before is null ? string.Empty : Rule(cell.Before);
        return [popover, string.Empty, Word(result), Rule(result) + (before.Length == 0 || before == Rule(result) ? string.Empty : "; before: " + before)];
    }

    /// <summary>
    /// Writes a cell.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="texts">What it contains.</param>
    /// <param name="columns">The number of columns with this content.</param>
    private static void WriteCell(HtmlWriter html, string[] texts, int columns)
    {
        html.Start("td");
        if (columns > 1)
        {
            html.Attribute("colspan", HtmlWriterExtensions.Number(columns));
        }

        if (texts[1].Length > 0)
        {
            html.Attribute("data-c", texts[1]);
        }

        ValuePopovers.Invoker(html, texts[0], null);
        if (texts[1].Length > 0)
        {
            html.Element("strong", texts[2]);
        }
        else
        {
            html.Text(texts[2]);
        }

        html.Element("small", texts[3]).End().End();
    }

    /// <summary>
    /// Returns the words for a result.
    /// </summary>
    /// <param name="verdict">The result.</param>
    /// <returns>The words.</returns>
    private static string Word(Verdict verdict) => verdict.Allowed switch
    {
        true => "✅ Allowed",
        false => "🚫 Blocked",
        null => "❔ Not certain",
    };

    /// <summary>
    /// Names the rule that decides, or the first one that may decide.
    /// </summary>
    /// <param name="verdict">The result.</param>
    /// <returns>The words.</returns>
    private static string Rule(Verdict verdict)
    {
        if (verdict.Allowed is not null || verdict.Maybe.Count == 0)
        {
            return "rule " + verdict.Rule.Number;
        }

        return $"depends on rule {verdict.Maybe[0].Number}{(verdict.Maybe.Count > 1 ? $" and {HtmlWriterExtensions.Number(verdict.Maybe.Count - 1)} more" : string.Empty)}";
    }
}
