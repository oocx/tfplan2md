using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Renders <c>azurerm_firewall_application_rule_collection</c> resources composed onto <see cref="DefaultResourceRenderer"/>
/// so top-level attributes, changed header diffs, tags, large values, findings, annotations, and actions stay visible.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal sealed class FirewallAppRuleRenderer : AzureRmDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FirewallAppRuleRenderer"/> class.
    /// </summary>
    public FirewallAppRuleRenderer()
        : base("azurerm_firewall_application_rule_collection")
    {
    }

    /// <inheritdoc />
    public override void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        if (change.ResourceChange is null)
        {
            base.Render(writer, change, context);
            return;
        }

        var format = FirewallCollectionRendererSupport.ResolveLargeValueFormat(context);
        var viewModel = FirewallApplicationRuleCollectionViewModelFactory.Build(change.MaskedResourceChange()!, change.ProviderName, format);

        // Fall back to default renderer when no rule data is available (e.g. all values are computed).
        if (viewModel.RuleChanges.Count == 0 && viewModel.AfterRules.Count == 0 && viewModel.BeforeRules.Count == 0)
        {
            base.Render(writer, change, context);
            return;
        }

        var changedHeaders = FirewallCollectionRendererSupport.GetChangedHeaderAttributes(change);

        RenderComposed(writer, change, context, new DefaultResourceRendererOptions
        {
            RenderPreTableSection = (w, _, _) => FirewallCollectionRendererSupport.WriteHeaderBar(w, viewModel.Name, viewModel.Priority, viewModel.Action, changedHeaders),
            ExcludePath = (_, _, path) => FirewallCollectionRendererSupport.ShouldExcludePath(path, changedHeaders),
            RenderAdditionalSection = (w, c, ctx) => FirewallRuleTableWriter.RenderAppRulesSection(w, c, ctx, viewModel),
            SuppressNoChangesMessage = (_, _) => true
        });
    }
}
