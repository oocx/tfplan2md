using AwesomeAssertions;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Snapshot tests for the AzureRM provider views of the HTML report (§3.7 step 4).
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views).
/// </summary>
public partial class HtmlSnapshotTests
{
    /// <summary>
    /// Covers the firewall network rule collection view: the header fields, a create, an update with added, changed and
    /// removed rules, and a delete; no specialised-view notice.
    /// </summary>
    [Test]
    public void FirewallNetworkRuleCollections_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "firewall-rule-changes.json"), mappingPath: null);

        html.Should().Contain("<section class=\"rule-table\"", because: "the rules are shown as a rule table")
            .And.Contain("<dl class=\"rule-header\"", because: "unchanged header fields are shown above the table")
            .And.NotContain("Specialised view not yet available", because: "firewall rule collections have an HTML view");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azurerm-firewall-network-rules.html", html);
    }

    /// <summary>
    /// Covers the NSG view: inline security rules on create, update and delete as rule tables, and a group with
    /// separate rule resources merged into it, which keeps the generic view; no specialised-view notice.
    /// </summary>
    [Test]
    public void NetworkSecurityGroups_MatchesSnapshot()
    {
        var inline = Render(Path.Combine("TestData", "nsg-rule-changes.json"), mappingPath: null);
        var merged = Render(Path.Combine("TestData", "nsg-multi-address-prefixes-plan.json"), mappingPath: null);

        inline.Should().Contain("aria-label=\"Security Rules of azurerm_network_security_group.app\"", because: "inline rules are shown as a rule table")
            .And.NotContain("Specialised view not yet available", because: "security groups have an HTML view");
        merged.Should().NotContain("Specialised view not yet available", because: "merged rule resources keep the generic view, as in markdown");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azurerm-nsg-rules.html", inline);
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azurerm-nsg-merged-rules.html", merged);
    }

    /// <summary>
    /// Covers the firewall policy rule collection group view: one section per changed collection in priority order, a
    /// changed priority, "No rule changes.", and create and delete; no specialised-view notice.
    /// </summary>
    [Test]
    public void FirewallPolicyRuleCollectionGroups_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "firewall-policy-rule-collection-group-plan.json"), mappingPath: null);

        html.Should().Contain("<p class=\"rule-collection\">", because: "each collection has a heading")
            .And.Contain("No rule changes.", because: "a collection whose rules did not change says so")
            .And.NotContain("Specialised view not yet available", because: "rule collection groups have an HTML view");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azurerm-firewall-policy-rule-collection-groups.html", html);
    }

    /// <summary>
    /// Covers the role assignment view: the description paragraph, scope, role and principal first, and the ABAC
    /// condition section with its summary table, raw condition and referenced IDs; no specialised-view notice.
    /// </summary>
    [Test]
    public void RoleAssignments_MatchesSnapshot()
    {
        var condition = Render(Path.Combine("TestData", "issue-695-condition-plan.json"), mappingPath: null);
        var assignments = Render(Path.Combine("TestData", "role-assignments.json"), mappingPath: null);

        condition.Should().Contain("<section class=\"condition\"", because: "the condition has its own section")
            .And.Contain("<p class=\"description\">", because: "the description is a paragraph")
            .And.NotContain("Specialised view not yet available", because: "role assignments have an HTML view");
        assignments.Should().NotContain("Specialised view not yet available", because: "role assignments have an HTML view");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azurerm-role-assignment-condition.html", condition);
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azurerm-role-assignments.html", assignments);
    }
}
