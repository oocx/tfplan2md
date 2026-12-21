using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;

namespace Oocx.TfPlan2Md.Providers.AzApi.Helpers;

/// <summary>
/// Decides which part of an AzAPI resource view shows an attribute: the metadata, the body, the output or the attribute
/// table. The markdown renderers and the HTML views share these rules.
/// Related features: docs/features/163-complete-attribute-rendering/specification.md,
/// docs/features/171-html-output/architecture.md (§3.3, format-neutral provider models).
/// </summary>
internal static class AzApiAttributeOwnership
{
    /// <summary>
    /// Identifies top-level attributes in <paramref name="managedAttributes"/> that changed on two-sided actions
    /// or are large, so they flow to the attribute table instead of single-sided metadata tables.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="managedAttributes">Attribute names rendered by custom header/metadata sections.</param>
    /// <returns>Set of attribute names delegated to default attribute/large-value rendering.</returns>
    internal static HashSet<string> GetDelegatedTopLevelAttributes(
        ResourceChangeModel change,
        IReadOnlySet<string> managedAttributes)
    {
        var delegated = new HashSet<string>(StringComparer.Ordinal);
        var isTwoSided = IsTwoSidedAction(change.Action);

        foreach (var attribute in change.AttributeChanges)
        {
            if (!managedAttributes.Contains(attribute.Name))
            {
                continue;
            }

            if (attribute.IsLarge || (isTwoSided && AttributeChangeDetection.IsChanged(change, attribute)))
            {
                delegated.Add(attribute.Name);
            }
        }

        return delegated;
    }

    /// <summary>
    /// Determines whether an attribute path equals <paramref name="root"/> or descends from it.
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <param name="root">The root attribute name.</param>
    /// <returns><c>true</c> if matched; otherwise <c>false</c>.</returns>
    internal static bool MatchesPathPrefix(string path, string root)
        => string.Equals(path, root, StringComparison.Ordinal)
           || path.StartsWith(root + ".", StringComparison.Ordinal)
           || path.StartsWith(root + "[", StringComparison.Ordinal);

    /// <summary>
    /// Determines whether a resource action renders two-sided Before/After columns.
    /// </summary>
    /// <param name="action">Normalized Terraform action name.</param>
    /// <returns><c>true</c> for update or replace actions; otherwise <c>false</c>.</returns>
    internal static bool IsTwoSidedAction(string action)
        => action is TerraformActions.Update or TerraformActions.Replace;
}
