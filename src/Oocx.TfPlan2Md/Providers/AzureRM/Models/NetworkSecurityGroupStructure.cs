using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// The format-neutral structure of an <c>azurerm_network_security_group</c>, which both the markdown and the HTML views
/// read: the inline security rule list, its table columns, and the child group that holds separate
/// <c>azurerm_network_security_rule</c> resources merged into the group.
/// </summary>
/// <remarks>
/// Related feature: docs/features/012 (NSG rules), docs/issues/112-missing-nsg-rule-report/analysis.md (merged rules),
/// docs/features/171-html-output/architecture.md (§3.3 neutral view models).
/// </remarks>
internal static class NetworkSecurityGroupStructure
{
    /// <summary>The list that holds the inline rules.</summary>
    internal const string RuleList = "security_rule";

    /// <summary>The label of the child group that holds the merged rule resources.</summary>
    internal const string SecurityRulesLabel = "Security Rules";

    /// <summary>
    /// The columns of the rule table. An address or port column shows the plural list and the singular value, of which
    /// a rule sets one.
    /// </summary>
    internal static readonly IReadOnlyList<ElementColumn> Columns =
    [
        new("Priority", ["priority"]),
        new("Direction", ["direction"]),
        new("Access", ["access"]),
        new("Protocol", ["protocol"]),
        new("Source Addresses", ["source_address_prefixes", "source_address_prefix"], FormatAs: "source_address_prefix"),
        new("Source Ports", ["source_port_ranges", "source_port_range"], FormatAs: "source_ports"),
        new("Destination Addresses", ["destination_address_prefixes", "destination_address_prefix"], FormatAs: "destination_address_prefix"),
        new("Destination Ports", ["destination_port_ranges", "destination_port_range"], FormatAs: "destination_ports"),
        new("Description", ["description"]),
    ];

    /// <summary>
    /// Finds the child group that holds separate rule resources merged into the security group.
    /// </summary>
    /// <param name="change">The security group.</param>
    /// <returns>The group, or <c>null</c> when the rules are inline.</returns>
    internal static ChildResourceGroup? MergedSecurityRulesGroup(ResourceChangeModel change)
        => change.ChildResourceGroups.FirstOrDefault(group =>
            string.Equals(group.Label, SecurityRulesLabel, StringComparison.OrdinalIgnoreCase)
            && group.HasExternalResources);
}
