using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Change-detection regression tests for custom views whose layout depends on whether a value changed. A changed
/// sensitive value shows <c>(sensitive)</c> on both sides, so a view that compares the displayed values sees no change;
/// these tests require the view to treat it as a change, exactly like a changed non-sensitive value (code review round 5).
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D, Maintainer decisions 4 and 5).
/// </summary>
public class SensitiveChangeDetectionTests
{
    /// <summary>Provider name of the AzureRM provider.</summary>
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";

    /// <summary>Provider name of the Azure DevOps provider.</summary>
    private const string AzureDevOps = "registry.terraform.io/microsoft/azuredevops";

    /// <summary>
    /// Verifies that a changed sensitive firewall network rule collection header (<c>priority</c>) moves from the
    /// single-sided header bar to the two-sided attribute table as a masked change row (code review round 5, major).
    /// </summary>
    [Test]
    public void Render_FirewallNetworkRuleCollectionChangedSensitiveHeader_MovesToAttributeTable()
    {
        const string before = """{"name": "net-rules", "azure_firewall_name": "fw", "resource_group_name": "rg", "priority": 100, "action": "Allow", "rule": [{"name": "rule-a", "protocols": ["TCP"], "source_addresses": ["10.1.0.0/16"], "destination_addresses": ["10.2.0.0/16"], "destination_ports": ["443"], "source_ip_groups": [], "destination_ip_groups": [], "destination_fqdns": [], "description": ""}]}""";
        var after = before.Replace("\"priority\": 100", "\"priority\": 200", StringComparison.Ordinal);
        const string marks = """{"priority": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_firewall_network_rule_collection", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("100").And.NotContain("200");
        block.Should().NotContain("**Priority:**", "the changed header leaves the single-sided header bar");
        block.Split('\n').Should().Contain(
            line => line.StartsWith("| priority |", StringComparison.Ordinal) && line.Contains("(sensitive)", StringComparison.Ordinal),
            "the changed sensitive header shows as a masked change row");
        block.Should().Contain("**Collection:** `net-rules`", "unchanged headers stay in the header bar");
    }

    /// <summary>
    /// Verifies that a changed sensitive firewall application rule collection header (<c>action</c>) moves from the
    /// single-sided header bar to the two-sided attribute table as a masked change row (code review round 5, major).
    /// </summary>
    [Test]
    public void Render_FirewallApplicationRuleCollectionChangedSensitiveHeader_MovesToAttributeTable()
    {
        const string before = """{"name": "app-rules", "azure_firewall_name": "fw", "resource_group_name": "rg", "priority": 300, "action": "Allow", "rule": [{"name": "rule-a", "description": "", "source_addresses": ["10.1.0.0/16"], "source_ip_groups": [], "target_fqdns": ["example.com"], "fqdn_tags": [], "protocol": [{"port": 443, "type": "Https"}]}]}""";
        var after = before.Replace("\"action\": \"Allow\"", "\"action\": \"Deny\"", StringComparison.Ordinal);
        const string marks = """{"action": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_firewall_application_rule_collection", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("Deny").And.NotContain("Allow");
        block.Should().NotContain("**Action:**", "the changed header leaves the single-sided header bar");
        block.Split('\n').Should().Contain(
            line => line.StartsWith("| action |", StringComparison.Ordinal) && line.Contains("(sensitive)", StringComparison.Ordinal),
            "the changed sensitive header shows as a masked change row");
        block.Should().Contain("**Priority:** `300`", "unchanged headers stay in the header bar");
    }

    /// <summary>
    /// Verifies that an unchanged sensitive firewall rule collection header stays masked in the header bar and does not
    /// move to the attribute table.
    /// </summary>
    [Test]
    public void Render_FirewallNetworkRuleCollectionUnchangedSensitiveHeader_StaysInHeaderBar()
    {
        const string before = """{"name": "net-rules", "azure_firewall_name": "fw", "resource_group_name": "rg", "priority": 100, "action": "Allow", "rule": [{"name": "rule-a", "protocols": ["TCP"], "source_addresses": ["10.1.0.0/16"], "destination_addresses": ["10.2.0.0/16"], "destination_ports": ["443"], "source_ip_groups": [], "destination_ip_groups": [], "destination_fqdns": [], "description": ""}]}""";
        var after = before.Replace("\"443\"", "\"8443\"", StringComparison.Ordinal);
        const string marks = """{"priority": true}""";

        var block = ResourceBlock(Render(Plan("azurerm_firewall_network_rule_collection", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().Contain("**Priority:** `(sensitive)`");
        block.Should().NotContain("| priority |");
    }

    /// <summary>
    /// Verifies that a changed sensitive firewall policy rule collection priority shows <c>before → after</c> in the
    /// collection heading, both masked, like a changed non-sensitive priority (round 6 audit).
    /// </summary>
    [Test]
    public void Render_FirewallPolicyCollectionChangedSensitivePriority_HeadingShowsChange()
    {
        const string rule = """{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":null}""";
        var before = $$"""{"name":"rcg","priority":500,"firewall_policy_id":"x","nat_rule_collection":[],"network_rule_collection":[{"name":"C","priority":170,"action":"Allow","rule":[{{rule}}]}],"application_rule_collection":[]}""";
        var after = before.Replace("\"priority\":170", "\"priority\":175", StringComparison.Ordinal);
        const string marks = """{"network_rule_collection":[{"priority":true}]}""";

        var block = ResourceBlock(Render(Plan("azurerm_firewall_policy_rule_collection_group", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("170").And.NotContain("175");
        block.Should().Contain("— priority `(sensitive)` → `(sensitive)`");
    }

    /// <summary>
    /// Verifies that an unchanged sensitive firewall policy rule collection priority shows a single masked value.
    /// </summary>
    [Test]
    public void Render_FirewallPolicyCollectionUnchangedSensitivePriority_HeadingShowsSingleValue()
    {
        const string rule = """{"name":"a","protocols":["TCP"],"source_addresses":["10.1.0.0/16"],"source_ip_groups":[],"destination_addresses":["10.0.0.4"],"destination_ip_groups":[],"destination_fqdns":[],"destination_ports":["443"],"description":null}""";
        var before = $$"""{"name":"rcg","priority":500,"firewall_policy_id":"x","nat_rule_collection":[],"network_rule_collection":[{"name":"C","priority":170,"action":"Allow","rule":[{{rule}}]}],"application_rule_collection":[]}""";
        var after = before.Replace("\"443\"", "\"8443\"", StringComparison.Ordinal);
        const string marks = """{"network_rule_collection":[{"priority":true}]}""";

        var block = ResourceBlock(Render(Plan("azurerm_firewall_policy_rule_collection_group", AzureRm, ["update"], before, after, marks, marks)), "ex");

        block.Should().Contain("— priority `(sensitive)`, ");
        block.Should().NotContain("`(sensitive)` → `(sensitive)`");
    }

    /// <summary>
    /// Verifies that a changed sensitive uncolumned variable attribute shows as a changed line (before and after, both
    /// masked) in the modified variable row, not as an unchanged line (round 6 audit).
    /// </summary>
    [Test]
    public void Render_VariableGroupChangedSensitiveExtra_ShowsChangedLines()
    {
        const string before = """{"name": "vg", "project_id": "p", "description": "", "allow_access": false, "key_vault": [], "variable": [{"name": "beta", "value": "b", "secret_value": "", "is_secret": false, "content_type": "", "enabled": false, "expires": "", "note": "LEAKNOTE_OLD"}]}""";
        var after = before.Replace("LEAKNOTE_OLD", "LEAKNOTE_NEW", StringComparison.Ordinal);
        const string marks = """{"variable": [{"note": true}]}""";

        var block = ResourceBlock(Render(Plan("azuredevops_variable_group", AzureDevOps, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAKNOTE");
        var row = block.Split('\n').Single(line => line.Contains("`beta`", StringComparison.Ordinal) && line.StartsWith("| 🔄", StringComparison.Ordinal));
        CountOf(row, "note: (sensitive)").Should().Be(2, "the changed attribute shows a masked before line and a masked after line");
    }

    /// <summary>
    /// Verifies that an unchanged sensitive uncolumned variable attribute shows as a single unchanged line.
    /// </summary>
    [Test]
    public void Render_VariableGroupUnchangedSensitiveExtra_ShowsSingleLine()
    {
        const string before = """{"name": "vg", "project_id": "p", "description": "", "allow_access": false, "key_vault": [], "variable": [{"name": "beta", "value": "b", "secret_value": "", "is_secret": false, "content_type": "", "enabled": false, "expires": "", "note": "LEAKNOTE"}]}""";
        var after = before.Replace("\"value\": \"b\"", "\"value\": \"c\"", StringComparison.Ordinal);
        const string marks = """{"variable": [{"note": true}]}""";

        var block = ResourceBlock(Render(Plan("azuredevops_variable_group", AzureDevOps, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAKNOTE");
        var row = block.Split('\n').Single(line => line.Contains("`beta`", StringComparison.Ordinal) && line.StartsWith("| 🔄", StringComparison.Ordinal));
        CountOf(row, "note: (sensitive)").Should().Be(1, "the unchanged attribute shows once");
    }

    /// <summary>
    /// Verifies that a changed sensitive uncolumned build definition variable attribute shows as a changed line (before
    /// and after, both masked) in the modified variable row (round 6 audit).
    /// </summary>
    [Test]
    public void Render_BuildDefinitionChangedSensitiveVariableExtra_ShowsChangedLines()
    {
        const string before = """{"name": "bd", "path": "\\", "project_id": "p", "agent_pool_name": "Azure Pipelines", "ci_trigger": [], "repository": [], "variable": [{"name": "beta", "value": "b", "secret_value": "", "is_secret": false, "allow_override": true, "note": "LEAKNOTE_OLD"}]}""";
        var after = before.Replace("LEAKNOTE_OLD", "LEAKNOTE_NEW", StringComparison.Ordinal);
        const string marks = """{"variable": [{"note": true}]}""";

        var block = ResourceBlock(Render(Plan("azuredevops_build_definition", AzureDevOps, ["update"], before, after, marks, marks)), "ex");

        block.Should().NotContain("LEAKNOTE");
        var row = block.Split('\n').Single(line => line.Contains("beta", StringComparison.Ordinal) && line.StartsWith("| 🔄", StringComparison.Ordinal));
        CountOf(row, "note: (sensitive)").Should().Be(2, "the changed attribute shows a masked before line and a masked after line");
    }

    /// <summary>
    /// Counts the occurrences of <paramref name="value"/> in <paramref name="text"/>.
    /// </summary>
    private static int CountOf(string text, string value)
        => (text.Length - text.Replace(value, string.Empty, StringComparison.Ordinal).Length) / value.Length;
}
