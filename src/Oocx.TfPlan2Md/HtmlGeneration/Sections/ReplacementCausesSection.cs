using Oocx.TfPlan2Md.HtmlGeneration.Views;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;

namespace Oocx.TfPlan2Md.HtmlGeneration.Sections;

/// <summary>
/// Writes the drawing of replacement causes: one tree per edit that starts replacements, as nested lists, so it reads the
/// same without the stylesheet.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Writes every part of the section (docs/features/171-html-output/).")]
internal static class ReplacementCausesSection
{
    /// <summary>The id of the heading.</summary>
    private const string HeadingId = "replacement-causes-heading";

    /// <summary>The most levels that are drawn from left to right. A longer chain is drawn from top to bottom.</summary>
    private const int MaxColumns = 3;

    /// <summary>The most results of one resource that are open.</summary>
    private const int MaxOpen = 12;

    /// <summary>
    /// Writes the section when a replacement or change is the result of another replacement.
    /// </summary>
    /// <param name="context">The report context.</param>
    internal static void Write(HtmlReportContext context)
    {
        if (context.PlanInsights.Causes is not { } causes)
        {
            return;
        }

        var html = context.Writer;
        html.Start("section", "replacement-causes").Attribute("aria-labelledby", HeadingId);
        html.Heading(2, HeadingId, "Replacement causes");
        html.Element("p", "Each drawing starts with the change that comes first. Every other resource in it gets a new value from the resource before it.");
        foreach (var chain in causes.Chains)
        {
            html.Element("h3", Title(chain));
            html.Start("ul", "chain");
            if (chain.Depth() > MaxColumns)
            {
                html.Attribute("data-rows");
            }

            WriteBranch(context, chain, isStart: true);
            html.End();
            CauseTable.Write(context, chain);
        }

        if (causes.Unexplained.Count > 0)
        {
            html.Element("h3", "Replaced, but the plan does not name the full cause");
            html.Start("ul", "chain").Attribute("data-single");
            foreach (var node in causes.Unexplained)
            {
                WriteBranch(context, new CauseBranch(node, [], IsLink: false, []), isStart: false);
            }

            html.End();
        }

        WriteGaps(context, causes.Gaps);
        html.End();
    }

    /// <summary>
    /// Writes a node and what follows from it.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="branch">The branch.</param>
    /// <param name="isStart">Whether the node starts the chain.</param>
    private static void WriteBranch(HtmlReportContext context, CauseBranch branch, bool isStart)
    {
        var html = context.Writer;
        html.Start("li");
        CauseNodeView.Write(context, branch, isStart);
        if (branch.Branches.Count > 0)
        {
            html.Start("ul");
            var open = branch.Branches.Count > MaxOpen ? MaxOpen - 1 : branch.Branches.Count;
            foreach (var result in branch.Branches.Take(open))
            {
                WriteBranch(context, result, isStart: false);
            }

            if (open < branch.Branches.Count)
            {
                html.Start("li").Start("details").Element("summary", $"Show {HtmlWriterExtensions.Number(branch.Branches.Count - open)} more").Start("ul");
                foreach (var result in branch.Branches.Skip(open))
                {
                    WriteBranch(context, result, isStart: false);
                }

                html.End().End().End();
            }

            html.End();
        }

        html.End();
    }

    /// <summary>
    /// Writes which changed resources are left out because the plan does not name the source of a new value.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="gaps">The resources.</param>
    private static void WriteGaps(HtmlReportContext context, IReadOnlyList<ResourceChangeModel> gaps)
    {
        if (gaps.Count == 0)
        {
            return;
        }

        var html = context.Writer;
        html.Start("details").Element("summary", $"{HtmlWriterExtensions.Number(gaps.Count)} changed {(gaps.Count == 1 ? "resource is" : "resources are")} not drawn: the plan does not name the source of a new value");
        html.Start("ul");
        foreach (var gap in gaps)
        {
            html.Start("li");
            context.WriteCardLink(gap, gap.Address);
            html.End();
        }

        html.End().End();
    }

    /// <summary>
    /// Says what the start of a chain leads to, such as "1 edit replaces 4 resources and changes 2 more".
    /// </summary>
    /// <param name="chain">The chain.</param>
    /// <returns>The title.</returns>
    private static string Title(CauseBranch chain)
    {
        var start = chain.Node;
        var resources = chain.Nodes().SelectMany(node => node.Instances).Distinct<ResourceChangeModel>(ReferenceEqualityComparer.Instance).ToList();
        var replaced = resources.Count(CauseFinder.IsReplaced);
        var changed = resources.Count(resource => resource.Action == TerraformActions.Update);
        var (count, subject) = start switch
        {
            { Edits.Count: > 0 } => (start.Edits.Count * start.Instances.Count, "edit"),
            { Resource.Action: TerraformActions.Create } => (start.Instances.Count, "added resource"),
            _ => (start.Instances.Count, "replacement"),
        };

        // An edit replaces its own resource too. A replacement does not cause itself.
        replaced -= subject == "replacement" ? start.Instances.Count : 0;
        var plural = count == 1 ? string.Empty : "s";
        var verb = count == 1 ? "s" : string.Empty;
        var replaces = replaced == 0 ? string.Empty : $" replace{verb} {Resources(replaced)}";
        var changes = (replaced, changed) switch
        {
            (_, 0) => string.Empty,
            (0, _) => $" change{verb} {Resources(changed)}",
            _ => $" and change{verb} {HtmlWriterExtensions.Number(changed)} more",
        };
        return $"{HtmlWriterExtensions.Number(count)} {subject}{plural}{replaces}{changes}";
    }

    /// <summary>
    /// Counts resources in words.
    /// </summary>
    /// <param name="count">The number.</param>
    /// <returns>The text.</returns>
    private static string Resources(int count) => count == 1 ? "1 resource" : HtmlWriterExtensions.Number(count) + " resources";
}
