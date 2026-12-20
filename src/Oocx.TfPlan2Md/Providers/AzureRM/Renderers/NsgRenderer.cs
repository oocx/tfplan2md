using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Renders <c>azurerm_network_security_group</c> resources by composing rule tables onto <see cref="DefaultResourceRenderer"/>
/// so top-level NSG attributes, tags, large values, findings, annotations, and actions remain complete.
/// Related feature: docs/features/107-remove-scriban/specification.md.
/// </summary>
internal sealed class NsgRenderer : AzureRmDelegatingRenderer
{
    /// <summary>
    /// Composition options for merged parent-child NSG changes where rules live in child groups.
    /// </summary>
    private static readonly DefaultResourceRendererOptions MergedOptions = new()
    {
        SuppressNoAttributeChangesForNoOpParents = true
    };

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

        if (NsgMergedSecurityRulesRenderer.GetMergedSecurityRulesGroup(change) is not null)
        {
            RenderComposed(writer, change, context, MergedOptions);
            return;
        }

        var viewModel = NetworkSecurityGroupViewModelFactory.Build(change.MaskedResourceChange()!, change.ProviderName);

        // Fall back to default renderer when no rule data is available (e.g. all values are computed).
        if (viewModel.RuleChanges.Count == 0 && viewModel.AfterRules.Count == 0 && viewModel.BeforeRules.Count == 0)
        {
            base.Render(writer, change, context);
            return;
        }

        var visibleRuleChanges = VisibleChanges(change, viewModel.RuleChanges, context, rule => rule.Change);

        RenderComposed(writer, change, context, new DefaultResourceRendererOptions
        {
            ShouldRenderChildGroup = (_, group) => !string.Equals(group.Label, "Security Rules", StringComparison.OrdinalIgnoreCase),
            ExcludePath = (_, _, path) => IsNestedBlockPath(path, "security_rule"),
            RenderAdditionalSection = (w, c, _) => RenderInlineSecurityRules(w, c.Action, viewModel, visibleRuleChanges),
            SuppressNoChangesMessage = (_, _) => true
        });
    }

    /// <summary>
    /// Writes the inline security rules table when rules are shown for the current action and visibility mode.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="action">Terraform action.</param>
    /// <param name="viewModel">Built NSG view model.</param>
    /// <param name="visibleRuleChanges">Filtered rule change rows for update/replace.</param>
    private static void RenderInlineSecurityRules(
        MarkdownWriter writer,
        string action,
        NetworkSecurityGroupViewModel viewModel,
        IReadOnlyList<SecurityRuleChangeRowViewModel> visibleRuleChanges)
    {
        var isCreate = string.Equals(action, TerraformActions.Create, StringComparison.OrdinalIgnoreCase);
        var isDelete = string.Equals(action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase);
        var isForget = string.Equals(action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);

        if (!isCreate && !isDelete && !isForget && visibleRuleChanges.Count == 0)
        {
            if (viewModel.RuleChanges.Count > 0)
            {
                var hiddenCount = viewModel.RuleChanges.Count;
                var noun = hiddenCount == 1 ? "security rule" : "security rules";
                writer.ResourceHeading("Security Rules", 4);
                writer.BlankLine();
                writer.Paragraph($"_{hiddenCount} {noun} unchanged._");
                writer.BlankLine();
            }

            return;
        }

        writer.ResourceHeading("Security Rules", 4);
        writer.BlankLine();
        writer.TableHeader("Change", "Name", "Priority", "Direction", "Access", "Protocol", "Source Addresses", "Source Ports", "Destination Addresses", "Destination Ports", "Description");
        WriteRuleRows(writer, viewModel, visibleRuleChanges, isCreate, isDelete, isForget);
        writer.BlankLine();
    }

    /// <summary>
    /// Writes the security rule rows: all rules on create and delete, the shown rule changes otherwise.
    /// </summary>
    /// <param name="writer">Markdown writer.</param>
    /// <param name="viewModel">NSG view model.</param>
    /// <param name="visibleRuleChanges">Filtered change rows for updates.</param>
    /// <param name="isCreate">True for create actions.</param>
    /// <param name="isDelete">True for delete actions.</param>
    /// <param name="isForget">True for forget actions.</param>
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

            return;
        }

        if (isDelete || isForget)
        {
            var icon = isForget ? ActionIcons.Forget : ActionIcons.Delete;
            foreach (var rule in viewModel.BeforeRules)
            {
                writer.TableRow([icon, rule.Name, rule.Priority, rule.Direction, rule.Access, rule.Protocol, rule.SourceAddresses, rule.SourcePorts, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
            }

            return;
        }

        foreach (var rule in visibleRuleChanges)
        {
            writer.TableRow([rule.Change, rule.Name, rule.Priority, rule.Direction, rule.Access, rule.Protocol, rule.SourceAddresses, rule.SourcePorts, rule.DestinationAddresses, rule.DestinationPorts, rule.Description]);
        }
    }
}
