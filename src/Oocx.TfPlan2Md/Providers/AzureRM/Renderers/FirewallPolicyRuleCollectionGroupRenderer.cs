using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Renders <c>azurerm_firewall_policy_rule_collection_group</c> resources with one section per rule collection
/// (layout T1): group attributes in the normal attribute table, then each shown collection with a heading and a rule
/// table. Falls back to the generic renderer when a collection or rule list was not matched by name.
/// Related feature: docs/features/158-name-matched-object-lists/specification.md (F1–F15).
/// </summary>
internal sealed class FirewallPolicyRuleCollectionGroupRenderer : AzureRmDelegatingRenderer
{
    /// <summary>
    /// Generic renderer extended with the collection sections; collection rows are left out of its table.
    /// </summary>
    private readonly DefaultResourceRenderer _templateRenderer = new(
        renderAdditionalSection: RenderCollections,
        excludePath: FirewallPolicyRuleCollectionGroupViewModelFactory.IsCollectionPath);

    /// <summary>
    /// Initializes a new instance of the <see cref="FirewallPolicyRuleCollectionGroupRenderer"/> class.
    /// </summary>
    public FirewallPolicyRuleCollectionGroupRenderer()
        : base("azurerm_firewall_policy_rule_collection_group")
    {
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        if (change.ResourceChange is null || !FirewallPolicyRuleCollectionGroupEligibility.CanUseTemplate(change))
        {
            base.Render(writer, change, context);
            return;
        }

        _templateRenderer.Render(writer, change, context);
    }

    /// <summary>
    /// Writes the rule collection sections.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">The resource change.</param>
    /// <param name="context">The render context.</param>
    private static void RenderCollections(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        var options = new FirewallPolicyRenderOptions(
            context.ShowUnchangedValues,
            context.ShowSensitive,
            ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget));
        var viewModel = FirewallPolicyRuleCollectionGroupViewModelFactory.Build(change, options);

        foreach (var section in viewModel.Sections)
        {
            writer.ResourceHeading(section.Heading, 4);
            writer.BlankLine();
            if (section.NoRuleChanges)
            {
                writer.Paragraph("No rule changes.");
                writer.BlankLine();
                continue;
            }

            if (section.Rows.Count == 0)
            {
                continue;
            }

            writer.TableHeader(section.Headers);
            foreach (var row in section.Rows)
            {
                writer.TableRow(row);
            }

            writer.BlankLine();
        }
    }
}
