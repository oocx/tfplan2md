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
}
