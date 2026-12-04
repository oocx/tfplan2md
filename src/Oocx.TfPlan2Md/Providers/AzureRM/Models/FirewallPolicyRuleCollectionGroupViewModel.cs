using System.Collections.Generic;

namespace Oocx.TfPlan2Md.Providers.AzureRM.Models;

/// <summary>
/// The rule collection sections of an <c>azurerm_firewall_policy_rule_collection_group</c> (layout T1).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
/// <param name="Sections">The shown collections in display order.</param>
internal sealed record FirewallPolicyRuleCollectionGroupViewModel(IReadOnlyList<FirewallPolicyCollectionSection> Sections);

/// <summary>
/// One rule collection section: a heading and a rule table, or the statement that no rules changed.
/// </summary>
/// <param name="Type">The rule type, used for ordering.</param>
/// <param name="Name">The collection name, used for ordering.</param>
/// <param name="Priority">The collection priority, used for ordering.</param>
/// <param name="Heading">The formatted heading text (without the heading marker).</param>
/// <param name="Headers">The rule table headers.</param>
/// <param name="Rows">The formatted rule rows.</param>
/// <param name="NoRuleChanges">Whether the collection changed only at collection level.</param>
internal sealed record FirewallPolicyCollectionSection(
    FirewallPolicyRuleType Type,
    string Name,
    int Priority,
    string Heading,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    bool NoRuleChanges);
