using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Writes formatted markdown headers, Key Vault blocks, and variable tables for
/// <see cref="VariableGroupRenderer"/>.
/// </summary>
internal static class VariableGroupTableWriter
{
    /// <summary>
    /// Renders all custom additional sections (Key Vault integration and Variables) for a variable group change.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="action">Normalized Terraform action name.</param>
    /// <param name="viewModel">Populated variable group view model.</param>
    /// <param name="prepared">Prepared visibility and exclusion state.</param>
    internal static void RenderCustomSections(
        MarkdownWriter writer,
        string action,
        VariableGroupViewModel viewModel,
        PreparedVariableGroupState prepared)
    {
        if (prepared.RenderCustomKeyVault)
        {
            RenderKeyVaultSection(writer, viewModel.KeyVaultBlocks, action);
        }

        RenderVariablesSection(writer, action, viewModel, prepared.VisibleChanges);
    }

    /// <summary>
    /// Renders single-sided or unchanged name and description paragraphs above the attribute table.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="viewModel">Populated variable group view model.</param>
    /// <param name="delegatedHeaders">Header fields delegated to the standard attribute table.</param>
    internal static void RenderHeaderParagraphs(
        MarkdownWriter writer,
        VariableGroupViewModel viewModel,
        HashSet<string> delegatedHeaders)
    {
        if (!delegatedHeaders.Contains("name") && !string.IsNullOrWhiteSpace(viewModel.Name))
        {
            writer.Paragraph($"**Variable Group:** <code>{MarkdownHelpers.EscapeMarkdown(viewModel.Name)}</code>");
            writer.BlankLine();
        }

        if (!delegatedHeaders.Contains("description") && !string.IsNullOrWhiteSpace(viewModel.Description))
        {
            writer.Paragraph($"**Description:** <code>{MarkdownHelpers.EscapeMarkdown(viewModel.Description)}</code>");
            writer.BlankLine();
        }
    }

    /// <summary>
    /// Renders the Key Vault integration table for unchanged or single-sided states.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="blocks">Extracted Key Vault block view models.</param>
    /// <param name="action">Normalized Terraform action name.</param>
    internal static void RenderKeyVaultSection(MarkdownWriter writer, IReadOnlyList<KeyVaultRowViewModel> blocks, string action)
    {
        var heading = action switch
        {
            TerraformActions.Forget => "Key Vault Integration (removed from state)",
            TerraformActions.Delete => "Key Vault Integration (being deleted)",
            _ => "Key Vault Integration"
        };

        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.TableHeader("Name", "Service Endpoint ID", "Search Depth");
        foreach (var kv in blocks)
        {
            writer.TableRow([kv.Name, kv.ServiceEndpointId, kv.SearchDepth]);
        }

        writer.BlankLine();
    }

    /// <summary>
    /// Renders variable change rows or single-sided variable rows.
    /// </summary>
    /// <param name="writer">Markdown writer target.</param>
    /// <param name="action">Normalized Terraform action name.</param>
    /// <param name="viewModel">Populated variable group view model.</param>
    /// <param name="visibleChanges">Filtered change rows for update/replace or precomputed change rows.</param>
    internal static void RenderVariablesSection(
        MarkdownWriter writer,
        string action,
        VariableGroupViewModel viewModel,
        IReadOnlyList<VariableChangeRowViewModel> visibleChanges)
    {
        if (visibleChanges.Count > 0)
        {
            writer.ResourceHeading("Variables", 4);
            writer.BlankLine();
            writer.Raw("| Change | Name | Value | Enabled | Content Type | Expires |\n");
            writer.Raw("| ------ | ---- | ----- | ------- | ------------ | ------- |\n");
            foreach (var vc in visibleChanges)
            {
                writer.TableRow([vc.ChangeIcon, vc.Name, vc.Value, vc.Enabled, vc.ContentType, vc.Expires]);
            }

            writer.BlankLine();
            return;
        }

        if (action is TerraformActions.Update or TerraformActions.Replace or TerraformActions.ReplaceKeep)
        {
            return;
        }

        var isForget = string.Equals(action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase);
        var rows = viewModel.AfterVariables.Count > 0 ? viewModel.AfterVariables : viewModel.BeforeVariables;
        if (rows.Count == 0)
        {
            return;
        }

        string heading;
        if (viewModel.AfterVariables.Count > 0)
        {
            heading = "Variables";
        }
        else if (isForget)
        {
            heading = "Variables (removed from state)";
        }
        else
        {
            heading = "Variables (being deleted)";
        }

        writer.ResourceHeading(heading, 4);
        writer.BlankLine();
        writer.Raw("| Name | Value | Enabled | Content Type | Expires |\n");
        writer.Raw("| ---- | ----- | ------- | ------------ | ------- |\n");
        foreach (var v in rows)
        {
            writer.TableRow([v.Name, v.Value, v.Enabled, v.ContentType, v.Expires]);
        }

        writer.BlankLine();
    }
}
