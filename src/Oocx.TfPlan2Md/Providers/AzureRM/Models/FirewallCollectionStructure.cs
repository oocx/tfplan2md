using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// The format-neutral structure of an Azure Firewall rule collection (<c>azurerm_firewall_network_rule_collection</c>,
/// <c>azurerm_firewall_application_rule_collection</c>), which both the markdown and the HTML views read: the header
/// fields, which of them changed, the rule table's heading and its columns.
/// </summary>
/// <remarks>
/// Related feature: docs/features/002 and 040 (firewall rules), 163 (complete attribute rendering),
/// docs/features/171-html-output/architecture.md (§3.3 neutral view models).
/// </remarks>
internal static class FirewallCollectionStructure
{
    /// <summary>The list that holds the rules.</summary>
    internal const string RuleList = "rule";

    /// <summary>The header attributes, shown above the rule table while they do not change.</summary>
    internal static readonly IReadOnlyList<string> HeaderAttributes = ["name", "priority", "action"];

    /// <summary>The columns of a network rule collection's rule table.</summary>
    internal static readonly IReadOnlyList<ElementColumn> NetworkColumns =
    [
        new("Protocols", ["protocols"], FormatAs: "protocol"),
        new("Source Addresses", ["source_addresses"]),
        new("Destination Addresses", ["destination_addresses"]),
        new("Destination Ports", ["destination_ports"]),
        new("Description", ["description"]),
    ];

    /// <summary>The columns of an application rule collection's rule table.</summary>
    internal static readonly IReadOnlyList<ElementColumn> ApplicationColumns =
    [
        new("Protocols", ["protocols", "protocol"]),
        new("Source Addresses", ["source_addresses"]),
        new("Source IP Groups", ["source_ip_groups"]),
        new("Target FQDNs", ["target_fqdns"]),
        new("FQDN Tags", ["fqdn_tags"]),
        new("Description", ["description"]),
    ];

    /// <summary>
    /// Returns whether an attribute path belongs to the rules or to a header field the header shows.
    /// </summary>
    /// <param name="path">The attribute path.</param>
    /// <param name="changedHeaders">The header fields that changed, which stay in the attribute table.</param>
    /// <returns><c>true</c> when the path is shown by the collection view.</returns>
    internal static bool IsCollectionPath(string path, IReadOnlySet<string> changedHeaders)
    {
        if (string.Equals(path, RuleList, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(RuleList + "[", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(RuleList + ".", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return HeaderAttributes.Contains(path, StringComparer.Ordinal) && !changedHeaders.Contains(path);
    }

    /// <summary>
    /// Returns the header fields whose values differ on a two-sided change. A changed sensitive header shows
    /// <c>(sensitive)</c> on both sides, so the raw values decide (docs/issues/167-rendering-fixes/analysis.md, scope D).
    /// </summary>
    /// <param name="change">The resource.</param>
    /// <returns>The changed header fields, which belong in the before/after attribute table.</returns>
    internal static HashSet<string> ChangedHeaders(ResourceChangeModel change)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);
        if (change.Action is TerraformActions.Create or TerraformActions.Delete or TerraformActions.Forget)
        {
            return changed;
        }

        foreach (var attribute in change.AttributeChanges)
        {
            if (HeaderAttributes.Contains(attribute.Name, StringComparer.Ordinal) && AttributeChangeDetection.IsChanged(change, attribute))
            {
                changed.Add(attribute.Name);
            }
        }

        return changed;
    }

    /// <summary>
    /// Resolves the rule table's heading and side for one-sided actions (create, delete, forget).
    /// </summary>
    /// <param name="action">The Terraform action.</param>
    /// <param name="createHeading">The heading on create.</param>
    /// <param name="heading">The heading.</param>
    /// <param name="useBefore">Whether the rules come from the before state.</param>
    /// <returns><c>true</c> for a one-sided action; <c>false</c> for a two-sided change.</returns>
    internal static bool TryResolveSingleSideHeading(string action, string createHeading, out string heading, out bool useBefore)
    {
        (heading, useBefore) = action switch
        {
            _ when string.Equals(action, TerraformActions.Create, StringComparison.OrdinalIgnoreCase) => (createHeading, false),
            _ when string.Equals(action, TerraformActions.Delete, StringComparison.OrdinalIgnoreCase) => ("Rules (being deleted)", true),
            _ when string.Equals(action, TerraformActions.Forget, StringComparison.OrdinalIgnoreCase) => ("Rules (removed from state)", true),
            _ => (string.Empty, false),
        };
        return heading.Length > 0;
    }

    /// <summary>
    /// Returns the rule table's heading: the one-sided heading, or <c>Rule Changes</c>.
    /// </summary>
    /// <param name="action">The Terraform action.</param>
    /// <param name="createHeading">The heading on create.</param>
    /// <returns>The heading.</returns>
    internal static string Heading(string action, string createHeading)
        => TryResolveSingleSideHeading(action, createHeading, out var heading, out _) ? heading : "Rule Changes";
}
