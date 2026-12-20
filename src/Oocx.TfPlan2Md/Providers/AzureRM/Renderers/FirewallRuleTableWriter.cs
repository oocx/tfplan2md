using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Table-writing helpers for Azure Firewall network and application rule collection sections.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal static class FirewallRuleTableWriter
{
    /// <summary>
    /// Writes the single-sided or change table for a network rule collection.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Render context.</param>
    /// <param name="viewModel">Built network rule collection view model.</param>
    internal static void RenderNetworkRulesSection(
        MarkdownWriter writer,
        ResourceChangeModel change,
        IRenderContext context,
        FirewallNetworkRuleCollectionViewModel viewModel)
    {
        if (FirewallCollectionRendererSupport.TryResolveSingleSideHeading(change.Action, "Network Rules", out var singleSideHeading, out var useBefore))
        {
            var rows = useBefore ? viewModel.BeforeRules : viewModel.AfterRules;
            writer.ResourceHeading(singleSideHeading, 4);
            writer.BlankLine();
            writer.Raw("| Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |\n");
            writer.Raw("| ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |\n");
            foreach (var rule in rows)
            {
                writer.TableRow([rule.Name, rule.Protocols, rule.SourceAddresses, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }

            writer.BlankLine();
            return;
        }

        var visibleRuleChanges = FirewallCollectionRendererSupport.GetVisibleChanges(change, viewModel.RuleChanges, context, rule => rule.Change);
        if (visibleRuleChanges.Count == 0)
        {
            return;
        }

        writer.ResourceHeading("Rule Changes", 4);
        writer.BlankLine();
        writer.Raw("| Change | Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |\n");
        writer.Raw("| -------- | ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |\n");
        foreach (var rule in visibleRuleChanges)
        {
            writer.TableRow([rule.Change, rule.Name, rule.Protocols, rule.SourceAddresses, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Writes the single-sided or change table for an application rule collection.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    /// <param name="context">Render context.</param>
    /// <param name="viewModel">Built application rule collection view model.</param>
    internal static void RenderAppRulesSection(
        MarkdownWriter writer,
        ResourceChangeModel change,
        IRenderContext context,
        FirewallApplicationRuleCollectionViewModel viewModel)
    {
        if (FirewallCollectionRendererSupport.TryResolveSingleSideHeading(change.Action, "Application Rules", out var singleSideHeading, out var useBefore))
        {
            var rows = useBefore ? viewModel.BeforeRules : viewModel.AfterRules;
            writer.ResourceHeading(singleSideHeading, 4);
            writer.BlankLine();
            writer.TableHeader("Rule Name", "Protocols", "Source Addresses", "Source IP Groups", "Target FQDNs", "FQDN Tags", "Description");
            foreach (var rule in rows)
            {
                writer.TableRow([rule.Name, rule.Protocols, rule.SourceAddresses, rule.SourceIpGroups, rule.TargetFqdns, rule.FqdnTags, rule.Description]);
            }

            writer.BlankLine();
            return;
        }

        var visibleRuleChanges = FirewallCollectionRendererSupport.GetVisibleChanges(change, viewModel.RuleChanges, context, rule => rule.Change);
        if (visibleRuleChanges.Count == 0)
        {
            return;
        }

        writer.ResourceHeading("Rule Changes", 4);
        writer.BlankLine();
        writer.TableHeader("Change", "Rule Name", "Protocols", "Source Addresses", "Source IP Groups", "Target FQDNs", "FQDN Tags", "Description");
        foreach (var rule in visibleRuleChanges)
        {
            writer.TableRow([rule.Change, rule.Name, rule.Protocols, rule.SourceAddresses, rule.SourceIpGroups, rule.TargetFqdns, rule.FqdnTags, rule.Description]);
        }

        writer.BlankLine();
    }
}
