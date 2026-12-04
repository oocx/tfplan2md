using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.RenderTargets;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Base class for AzureRM resource renderers that delegate to <see cref="DefaultResourceRenderer"/> when
/// specialized rendering is not available.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal abstract class AzureRmDelegatingRenderer(string resourceType) : IResourceRenderer
{
    /// <summary>Shared details block style applied to all resource renderers.</summary>
    protected const string DetailsStyle = " style=\"margin-bottom:12px; border:1px solid rgb(var(--palette-neutral-10, 153, 153, 153)); padding:12px;\"";

    /// <summary>
    /// Default fallback renderer.
    /// </summary>
    private readonly DefaultResourceRenderer _defaultRenderer = new();

    /// <inheritdoc />
    public string ResourceType { get; } = resourceType;

    /// <inheritdoc />
    public virtual void Render(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        _defaultRenderer.Render(writer, change, context);
    }

    /// <summary>
    /// Writes the opening details tag and summary line for a resource change block.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">The resource change model providing summary and finding data.</param>
    /// <param name="context">The render context providing display mode settings.</param>
    internal static void WriteDetailsOpen(MarkdownWriter writer, ResourceChangeModel change, IRenderContext context)
    {
        var detailsTag = context.DetailsDisplayMode switch
        {
            DetailsDisplayMode.Open => "<details open",
            DetailsDisplayMode.Closed => "<details",
            _ => change.CodeAnalysisFindings.Count > 0 ? "<details open" : "<details"
        };

        var summary = change.SummaryHtml
            ?? $"{change.ActionSymbol}\u00A0{MarkdownHelpers.EscapeMarkdown(change.Type)} <b>{MarkdownHelpers.FormatCodeSummary(change.NameWithInstanceSuffix)}</b>";

        writer.Raw(detailsTag + DetailsStyle + ">\n");
        writer.Raw("<summary>");
        writer.Raw(summary);
        writer.Raw("</summary>\n");
        writer.Raw("<br>\n\n");
    }

    /// <summary>
    /// Renders shared import and forget action notes for a resource change.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="change">Resource change model.</param>
    protected static void RenderActionNotes(MarkdownWriter writer, ResourceChangeModel change)
    {
        ImportPriorStateNoteRenderer.Render(writer, change);
        ForgetActionNoteRenderer.Render(writer, change);
    }

    /// <summary>
    /// Returns the change rows to show on update and replace: unchanged rows only with
    /// <c>--show-unchanged-values</c> (U1).
    /// Related feature: docs/features/158-name-matched-object-lists/specification.md.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <param name="change">The resource change.</param>
    /// <param name="rows">All change rows.</param>
    /// <param name="context">The render context.</param>
    /// <param name="icon">Reads a row's change icon.</param>
    /// <returns>The rows to show.</returns>
    protected static IReadOnlyList<T> VisibleChanges<T>(ResourceChangeModel change, IReadOnlyList<T> rows, IRenderContext context, Func<T, string?> icon)
        => context.ShowUnchangedValues || change.Action is not (TerraformActions.Update or TerraformActions.Replace)
            ? rows
            : rows.Where(row => !string.Equals(icon(row), ActionIcons.Unchanged, StringComparison.Ordinal)).ToList();
}

/// <summary>
/// Renders <c>azurerm_network_security_group</c> resources using a structured security rule table.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal sealed class NsgRenderer : AzureRmDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NsgRenderer"/> class.
    /// </summary>
    public NsgRenderer()
        : base("azurerm_network_security_group")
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

        var mergedSecurityRules = NsgMergedSecurityRulesRenderer.GetMergedSecurityRulesGroup(change);
        if (mergedSecurityRules is not null)
        {
            NsgMergedSecurityRulesRenderer.Render(writer, change, context, mergedSecurityRules);
            return;
        }

        var viewModel = NetworkSecurityGroupViewModelFactory.Build(change.ResourceChange, change.ProviderName);

        var isCreate = string.Equals(change.Action, TerraformActions.Create, StringComparison.OrdinalIgnoreCase);
        var isDelete = string.Equals(change.Action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase);
        var isForget = string.Equals(change.Action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);

        // Fall back to default renderer when no rule data is available (e.g. all values are computed).
        if (viewModel.RuleChanges.Count == 0 && viewModel.AfterRules.Count == 0 && viewModel.BeforeRules.Count == 0)
        {
            base.Render(writer, change, context);
            return;
        }

        WriteDetailsOpen(writer, change, context);

        var visibleRuleChanges = VisibleChanges(change, viewModel.RuleChanges, context, rule => rule.Change);
        if (!isCreate && !isDelete && !isForget && visibleRuleChanges.Count == 0)
        {
            // All rules are unchanged and hidden: the heading and table are omitted (U2).
            RenderActionNotes(writer, change);
            writer.DetailsClose();
            writer.BlankLine();
            return;
        }

        // Heading is always "Security Rules" regardless of action type to preserve established output.
        writer.Heading("Security Rules", 4);
        writer.BlankLine();
        RenderActionNotes(writer, change);
        writer.TableHeader("Change", "Name", "Priority", "Direction", "Access", "Protocol", "Source Addresses", "Source Ports", "Destination Addresses", "Destination Ports", "Description");

        WriteRuleRows(writer, viewModel, visibleRuleChanges, isCreate, isDelete, isForget);

        writer.BlankLine();
        writer.DetailsClose();
        writer.BlankLine();
    }

    /// <summary>
    /// Writes the security rule rows: all rules on create and delete, the shown rule changes otherwise.
    /// </summary>
    private static void WriteRuleRows(
        MarkdownWriter writer,
        NetworkSecurityGroupViewModel viewModel,
        IReadOnlyList<SecurityRuleChangeRowViewModel> visibleRuleChanges,
        bool isCreate,
        bool isDelete,
        bool isForget)
    {
        if (isCreate)
        {
            foreach (var rule in viewModel.AfterRules)
            {
                writer.TableRow([ActionIcons.Add, rule.Name, rule.Priority, rule.Direction, rule.Access, rule.Protocol, rule.SourceAddresses, rule.SourcePorts, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }
        }
        else if (isDelete || isForget)
        {
            var icon = isForget ? ActionIcons.Forget : ActionIcons.Delete;
            foreach (var rule in viewModel.BeforeRules)
            {
                writer.TableRow([icon, rule.Name, rule.Priority, rule.Direction, rule.Access, rule.Protocol, rule.SourceAddresses, rule.SourcePorts, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }
        }
        else
        {
            foreach (var rule in visibleRuleChanges)
            {
                writer.TableRow([rule.Change, rule.Name, rule.Priority, rule.Direction, rule.Access, rule.Protocol, rule.SourceAddresses, rule.SourcePorts, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }
        }
    }
}

/// <summary>
/// Renders <c>azurerm_firewall_network_rule_collection</c> resources using a structured rule table.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal sealed class FirewallNetworkRuleRenderer : AzureRmDelegatingRenderer
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FirewallNetworkRuleRenderer"/> class.
    /// </summary>
    public FirewallNetworkRuleRenderer()
        : base("azurerm_firewall_network_rule_collection")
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

        var largeValueFormat = ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget);
        var viewModel = FirewallNetworkRuleCollectionViewModelFactory.Build(change.ResourceChange, change.ProviderName, largeValueFormat);

        var isCreate = string.Equals(change.Action, TerraformActions.Create, StringComparison.OrdinalIgnoreCase);
        var isDelete = string.Equals(change.Action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase);
        var isForget = string.Equals(change.Action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);

        // Fall back to default renderer when no rule data is available (e.g. all values are computed).
        if (viewModel.RuleChanges.Count == 0 && viewModel.AfterRules.Count == 0 && viewModel.BeforeRules.Count == 0)
        {
            base.Render(writer, change, context);
            return;
        }

        WriteDetailsOpen(writer, change, context);
        WriteFirewallCollectionHeader(writer, viewModel.Name, viewModel.Priority, viewModel.Action);
        RenderActionNotes(writer, change);

        if (isCreate)
        {
            writer.Heading("Network Rules", 4);
            writer.BlankLine();
            writer.Raw("| Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |\n");
            writer.Raw("| ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |\n");
            foreach (var rule in viewModel.AfterRules)
            {
                writer.TableRow([rule.Name, rule.Protocols, rule.SourceAddresses, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }
        }
        else if (isDelete || isForget)
        {
            writer.Heading(isForget ? "Rules (removed from state)" : "Rules (being deleted)", 4);
            writer.BlankLine();
            writer.Raw("| Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |\n");
            writer.Raw("| ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |\n");
            foreach (var rule in viewModel.BeforeRules)
            {
                writer.TableRow([rule.Name, rule.Protocols, rule.SourceAddresses, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }
        }
        else
        {
            var visibleRuleChanges = VisibleChanges(change, viewModel.RuleChanges, context, rule => rule.Change);
            if (visibleRuleChanges.Count > 0)
            {
                writer.Heading("Rule Changes", 4);
                writer.BlankLine();
                writer.Raw("| Change | Rule Name | Protocols | Source Addresses | Destination Addresses | Destination Ports | Description |\n");
                writer.Raw("| -------- | ----------- | ----------- | ------------------ | ---------------------- | ------------------- | ------------- |\n");
                foreach (var rule in visibleRuleChanges)
                {
                    writer.TableRow([rule.Change, rule.Name, rule.Protocols, rule.SourceAddresses, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
                }
            }
        }

        writer.BlankLine();
        writer.DetailsClose();
        writer.BlankLine();
    }

    /// <summary>
    /// Writes the collection header line with name, priority, and action.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="name">Collection name.</param>
    /// <param name="priority">Formatted priority value.</param>
    /// <param name="action">Formatted action value (Allow/Deny with icons).</param>
    private static void WriteFirewallCollectionHeader(MarkdownWriter writer, string? name, string? priority, string? action)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(name))
        {
            parts.Add($"**Collection:** `{MarkdownHelpers.EscapeMarkdown(name)}`");
        }

        if (!string.IsNullOrEmpty(priority))
        {
            parts.Add($"**Priority:** `{MarkdownHelpers.EscapeMarkdown(priority)}`");
        }

        if (!string.IsNullOrEmpty(action))
        {
            parts.Add($"**Action:** {action}");
        }

        if (parts.Count > 0)
        {
            writer.Paragraph(string.Join(" | ", parts));
        }
    }
}

/// <summary>
/// Renders <c>azurerm_firewall_application_rule_collection</c> resources using a structured rule table.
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

        var largeValueFormat = ReportModelBuilder.ConvertRenderTargetToLargeValueFormat(context.RenderTarget);
        var viewModel = FirewallApplicationRuleCollectionViewModelFactory.Build(change.ResourceChange, change.ProviderName, largeValueFormat);

        var isCreate = string.Equals(change.Action, TerraformActions.Create, StringComparison.OrdinalIgnoreCase);
        var isDelete = string.Equals(change.Action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase);
        var isForget = string.Equals(change.Action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);

        // Fall back to default renderer when no rule data is available (e.g. all values are computed).
        if (viewModel.RuleChanges.Count == 0 && viewModel.AfterRules.Count == 0 && viewModel.BeforeRules.Count == 0)
        {
            base.Render(writer, change, context);
            return;
        }

        WriteDetailsOpen(writer, change, context);
        WriteAppCollectionHeader(writer, viewModel.Name, viewModel.Priority, viewModel.Action);
        RenderActionNotes(writer, change);

        if (isCreate)
        {
            writer.Heading("Application Rules", 4);
            writer.BlankLine();
            writer.TableHeader("Rule Name", "Protocols", "Source Addresses", "Source IP Groups", "Target FQDNs", "FQDN Tags", "Description");
            foreach (var rule in viewModel.AfterRules)
            {
                writer.TableRow([rule.Name, rule.Protocols, rule.SourceAddresses, rule.SourceIpGroups, rule.TargetFqdns, rule.FqdnTags, rule.Description]);
            }
        }
        else if (isDelete || isForget)
        {
            writer.Heading(isForget ? "Rules (removed from state)" : "Rules (being deleted)", 4);
            writer.BlankLine();
            writer.TableHeader("Rule Name", "Protocols", "Source Addresses", "Source IP Groups", "Target FQDNs", "FQDN Tags", "Description");
            foreach (var rule in viewModel.BeforeRules)
            {
                writer.TableRow([rule.Name, rule.Protocols, rule.SourceAddresses, rule.SourceIpGroups, rule.TargetFqdns, rule.FqdnTags, rule.Description]);
            }
        }
        else
        {
            var visibleRuleChanges = VisibleChanges(change, viewModel.RuleChanges, context, rule => rule.Change);
            if (visibleRuleChanges.Count > 0)
            {
                writer.Heading("Rule Changes", 4);
                writer.BlankLine();
                writer.TableHeader("Change", "Rule Name", "Protocols", "Source Addresses", "Source IP Groups", "Target FQDNs", "FQDN Tags", "Description");
                foreach (var rule in visibleRuleChanges)
                {
                    writer.TableRow([rule.Change, rule.Name, rule.Protocols, rule.SourceAddresses, rule.SourceIpGroups, rule.TargetFqdns, rule.FqdnTags, rule.Description]);
                }
            }
        }

        writer.BlankLine();
        writer.DetailsClose();
        writer.BlankLine();
    }

    /// <summary>
    /// Writes the application rule collection header line with name, priority, and action.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="name">Collection name.</param>
    /// <param name="priority">Formatted priority value.</param>
    /// <param name="action">Formatted action value (Allow/Deny with icons).</param>
    private static void WriteAppCollectionHeader(MarkdownWriter writer, string? name, string? priority, string? action)
    {
        var parts = new List<string>();
        if (!string.IsNullOrEmpty(name))
        {
            parts.Add($"**Collection:** `{MarkdownHelpers.EscapeMarkdown(name)}`");
        }

        if (!string.IsNullOrEmpty(priority))
        {
            parts.Add($"**Priority:** `{MarkdownHelpers.EscapeMarkdown(priority)}`");
        }

        if (!string.IsNullOrEmpty(action))
        {
            parts.Add($"**Action:** {action}");
        }

        if (parts.Count > 0)
        {
            writer.Paragraph(string.Join(" | ", parts));
        }
    }
}

