using System.Collections.Generic;
using Oocx.TfPlan2Md.Reporting.Tables;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// The kind of rule a firewall policy rule collection holds.
/// </summary>
internal enum FirewallPolicyRuleType
{
    /// <summary>DNAT rules (<c>nat_rule_collection</c>).</summary>
    Nat,

    /// <summary>Network rules (<c>network_rule_collection</c>).</summary>
    Network,

    /// <summary>Application rules (<c>application_rule_collection</c>).</summary>
    Application,
}

/// <summary>
/// The format-neutral rule table columns of an <c>azurerm_firewall_policy_rule_collection_group</c>, by rule kind, which
/// both the markdown and the HTML views read.
/// </summary>
/// <remarks>
/// Related feature: docs/features/158-name-matched-object-lists/specification.md (F1–F15),
/// docs/features/171-html-output/architecture.md (§3.3 neutral view models).
/// </remarks>
internal static class FirewallPolicyRuleColumns
{
    /// <summary>The source column of every rule kind.</summary>
    private static readonly ElementColumn Source = new("Source", ["source_addresses", "source_ip_groups"]);

    /// <summary>The description column of every rule kind.</summary>
    private static readonly ElementColumn Description = new("Description", ["description"]);

    /// <summary>The protocols column of every rule kind.</summary>
    private static readonly ElementColumn Protocols = new("Protocols", ["protocols"]);

    /// <summary>The columns of a network rule collection.</summary>
    private static readonly IReadOnlyList<ElementColumn> NetworkColumns =
    [
        Protocols,
        Source,
        new("Destination", ["destination_addresses", "destination_ip_groups", "destination_fqdns"]),
        new("Ports", ["destination_ports"]),
        Description,
    ];

    /// <summary>The columns of an application rule collection.</summary>
    private static readonly IReadOnlyList<ElementColumn> ApplicationColumns =
    [
        Protocols,
        Source,
        new("Destination", ["destination_addresses", "destination_fqdns", "destination_urls", "destination_fqdn_tags", "web_categories"]),
        new("TLS inspection", ["terminate_tls"]),
        Description,
    ];

    /// <summary>The columns of a NAT rule collection.</summary>
    private static readonly IReadOnlyList<ElementColumn> NatColumns =
    [
        Protocols,
        Source,
        new("Destination", ["destination_address", "destination_ports"]),
        new("Translated", ["translated_address", "translated_fqdn", "translated_port"]),
        Description,
    ];

    /// <summary>
    /// Returns the columns of a rule kind.
    /// </summary>
    /// <param name="type">The rule kind.</param>
    /// <returns>The columns.</returns>
    internal static IReadOnlyList<ElementColumn> Columns(FirewallPolicyRuleType type) => type switch
    {
        FirewallPolicyRuleType.Nat => NatColumns,
        FirewallPolicyRuleType.Application => ApplicationColumns,
        _ => NetworkColumns,
    };

    /// <summary>
    /// Returns the rule kind of a collection list.
    /// </summary>
    /// <param name="listName">The collection list, such as <c>network_rule_collection</c>.</param>
    /// <returns>The rule kind.</returns>
    internal static FirewallPolicyRuleType TypeOf(string listName) => listName switch
    {
        "nat_rule_collection" => FirewallPolicyRuleType.Nat,
        "application_rule_collection" => FirewallPolicyRuleType.Application,
        _ => FirewallPolicyRuleType.Network,
    };
}
