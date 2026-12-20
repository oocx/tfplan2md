using System;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Renderers;

/// <summary>
/// Detects merged NSG security-rule child groups built by the parent-child resource model.
/// Rendering delegates to <see cref="DefaultResourceRenderer"/> via <see cref="NsgRenderer"/> so top-level NSG
/// attributes, tags, findings, annotations, and actions are preserved without duplicating details markup.
/// Related issue: docs/issues/112-missing-nsg-rule-report/analysis.md.
/// </summary>
internal static class NsgMergedSecurityRulesRenderer
{
    /// <summary>
    /// Finds the merged security-rules child group when separate NSG rule resources were attached to the parent.
    /// </summary>
    /// <param name="change">The resource change being rendered.</param>
    /// <returns>The merged security-rules group when present; otherwise, <c>null</c>.</returns>
    public static ChildResourceGroup? GetMergedSecurityRulesGroup(ResourceChangeModel change)
    {
        return change.ChildResourceGroups.FirstOrDefault(group =>
            string.Equals(group.Label, "Security Rules", StringComparison.OrdinalIgnoreCase)
            && group.HasExternalResources);
    }
}
