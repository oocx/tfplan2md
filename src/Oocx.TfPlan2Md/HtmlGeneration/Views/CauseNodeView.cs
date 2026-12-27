using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Causes;
using Oocx.TfPlan2Md.Reporting.Helpers;

namespace Oocx.TfPlan2Md.HtmlGeneration.Views;

/// <summary>
/// Writes one resource in the drawing of replacement causes: its action, its name with a link to its card, and why it is
/// replaced or changed.
/// </summary>
/// <remarks>
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 3).
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Maintainability", "CA1506:Avoid excessive class coupling", Justification = "Shows every kind of reason with the shared value views (docs/features/171-html-output/).")]
internal static class CauseNodeView
{
    /// <summary>The most instances that are linked; the cards of all of them link to the node.</summary>
    private const int MaxInstances = 10;

    /// <summary>
    /// Writes a node.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="branch">The node with its place in the drawing.</param>
    /// <param name="isStart">Whether it starts the chain.</param>
    internal static void Write(HtmlReportContext context, CauseBranch branch, bool isStart)
    {
        var html = context.Writer;
        var node = branch.Node;
        html.Start("div", "node").Attribute("data-action", node.Resource.Action);
        if (!branch.IsLink)
        {
            html.Attribute("id", context.PlanInsights.Id(node));
        }

        if (isStart)
        {
            html.Attribute("data-start");
        }

        html.Element("strong", ActionLabels.Label(node.Resource.Action));
        html.Start("p").Text(node.Resource.Type + " ");
        WriteName(context, node);
        html.End();
        WriteNewValues(html, branch);
        if (branch.IsLink)
        {
            html.Start("small").Text("has several causes, ").Link(context.PlanInsights.Id(node), "shown with the first one").End();
        }
        else
        {
            WriteReasons(context, node, isStart);
        }

        html.End();
    }

    /// <summary>
    /// Writes the name of the resource, or the name without an index and the instances it stands for.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="node">The node.</param>
    private static void WriteName(HtmlReportContext context, CauseNode node)
    {
        var html = context.Writer;
        var resource = node.Resource;
        if (!node.IsGroup)
        {
            context.WriteCardLink(resource, resource.NameWithInstanceSuffix);
            WriteModule(html, resource.ModuleAddress);
            return;
        }

        html.Code(resource.Name);
        var modules = node.Instances.Select(instance => instance.ModuleAddress).Distinct(StringComparer.Ordinal).ToList();
        if (modules.Count == 1)
        {
            WriteModule(html, modules[0]);
        }

        html.End().Start("small").Count(node.Instances.Count).Text(resource.Action == TerraformActions.Create ? " added instances: " : " replaced instances: ");
        for (var index = 0; index < Math.Min(node.Instances.Count, MaxInstances); index++)
        {
            var instance = node.Instances[index];
            html.Text(index == 0 ? string.Empty : ", ");
            context.WriteCardLink(instance, modules.Count == 1 ? TerraformResourceAddressFormatter.GetFinalResourceInstanceSuffix(instance.Address) : instance.Address);
        }

        html.Text(node.Instances.Count > MaxInstances ? $" and {HtmlWriterExtensions.Number(node.Instances.Count - MaxInstances)} more" : string.Empty);
    }

    /// <summary>
    /// Writes the module of a resource.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="module">The module address.</param>
    private static void WriteModule(HtmlWriter html, string? module)
    {
        if (!string.IsNullOrEmpty(module))
        {
            html.Text(" in ").Code(module);
        }
    }

    /// <summary>
    /// Writes which attributes get a new value from the resource before this one, and which from another one.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="branch">The node with its place in the drawing.</param>
    internal static void WriteNewValues(HtmlWriter html, CauseBranch branch)
    {
        if (branch.Attributes.Count > 0)
        {
            WriteAttributes(html, "gets a new ", branch.Attributes, branch.Node.Resource.Action == TerraformActions.Update ? ", stays in place" : string.Empty);
        }

        var others = branch.Node.NewValues.Except(branch.Attributes, StringComparer.Ordinal).ToList();
        if (!branch.IsLink && others.Count > 0)
        {
            WriteAttributes(html, branch.Attributes.Count > 0 ? "and a new " : "gets a new ", others, " from another resource");
        }
    }

    /// <summary>
    /// Writes a line with attribute names.
    /// </summary>
    /// <param name="html">The writer.</param>
    /// <param name="before">The text before the names.</param>
    /// <param name="attributes">The names.</param>
    /// <param name="after">The text after the names.</param>
    private static void WriteAttributes(HtmlWriter html, string before, IReadOnlyList<string> attributes, string after)
    {
        html.Start("small").Text(before);
        for (var index = 0; index < attributes.Count; index++)
        {
            html.Text(index == 0 ? string.Empty : ", ").Code(attributes[index]);
        }

        html.Text(after).End();
    }

    /// <summary>
    /// Writes the resource's own edits and the reasons that are no other resource.
    /// </summary>
    /// <param name="context">The report context.</param>
    /// <param name="node">The node.</param>
    /// <param name="isStart">Whether it starts the chain.</param>
    internal static void WriteReasons(HtmlReportContext context, CauseNode node, bool isStart)
    {
        var html = context.Writer;
        using var values = context.Values.BeginResource(node.Resource);
        var table = new AttributeTableContext(node.Resource, context);
        foreach (var edit in node.Edits)
        {
            html.Start("small").Element("b", isStart ? "Start: " : "Own edit: ").Code(edit.Attribute);
            WriteEdit(table, edit);
            html.End();
        }

        foreach (var text in node.Texts)
        {
            html.Start("small");
            InsightNotes.WriteParts(html, text);
            html.End();
        }
    }

    /// <summary>
    /// Writes the old and the new value of an edit. A list or a large value stays in the card.
    /// </summary>
    /// <param name="table">The resource.</param>
    /// <param name="edit">The edit.</param>
    private static void WriteEdit(AttributeTableContext table, CauseEdit edit)
    {
        var html = table.Report.Writer;
        if (edit.Row is not { IsLarge: false, Collection: null } row)
        {
            html.Text(" changes");
            return;
        }

        html.Text(" ");
        SameChangeTable.WriteSide(table, row, beforeSide: true, "del");
        html.Text(" → ");
        SameChangeTable.WriteSide(table, row, beforeSide: false, "ins");
    }
}
