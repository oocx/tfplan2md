using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests for the compact rule tables and the generic path rows of the AzureRM preview feedback (171 decisions.md,
/// Handoff 2026-12-21).
/// </summary>
public class HtmlRuleTableTests
{
    /// <summary>The ID of an IP group in a resource group, by the resource group's name.</summary>
    private static string IpGroup(string resourceGroup)
        => $"/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/{resourceGroup}/providers/Microsoft.Network/ipGroups/ipg-x";

    /// <summary>
    /// A chain of nested blocks that each hold only the next one is one header row with the path.
    /// </summary>
    [Test]
    public void NestedBlockChain_IsOneHeaderRowWithThePath()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "azurerm-vnet-separate-subnets-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        html.Should().Contain("delegation <code>webapp-delegation</code> › service_delegation <code>Microsoft.Web/serverFarms</code></th>");
    }

    /// <summary>
    /// A resource ID in a rule cell is one chip with its name; two IDs with the same name in one cell (a move to another
    /// resource group) keep their readable form, so the cell shows the resource groups.
    /// </summary>
    [Test]
    public void SameNameIds_KeepTheirReadableForm_InARuleCell()
    {
        var json = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_firewall_policy_rule_collection_group.g",
              "mode": "managed",
              "type": "azurerm_firewall_policy_rule_collection_group",
              "name": "g",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["update"],
                "before": { "name": "rcg", "priority": 100, "application_rule_collection": [], "nat_rule_collection": [],
                  "network_rule_collection": [{ "name": "C", "priority": 100, "action": "Allow", "rule": [
                    { "name": "moved", "protocols": ["TCP"], "source_addresses": [], "source_ip_groups": ["{{IpGroup("rg-a")}}"], "destination_addresses": ["10.0.0.2"], "destination_ip_groups": [], "destination_fqdns": [], "destination_ports": ["80"] },
                    { "name": "kept", "protocols": ["TCP"], "source_addresses": [], "source_ip_groups": ["{{IpGroup("rg-c")}}"], "destination_addresses": ["10.0.0.3"], "destination_ip_groups": [], "destination_fqdns": [], "destination_ports": ["80"] }
                  ] }] },
                "after": { "name": "rcg", "priority": 100, "application_rule_collection": [], "nat_rule_collection": [],
                  "network_rule_collection": [{ "name": "C", "priority": 100, "action": "Allow", "rule": [
                    { "name": "moved", "protocols": ["TCP"], "source_addresses": [], "source_ip_groups": ["{{IpGroup("rg-b")}}"], "destination_addresses": ["10.0.0.2"], "destination_ip_groups": [], "destination_fqdns": [], "destination_ports": ["80"] },
                    { "name": "kept", "protocols": ["TCP"], "source_addresses": [], "source_ip_groups": ["{{IpGroup("rg-c")}}"], "destination_addresses": ["10.0.0.3"], "destination_ip_groups": [], "destination_fqdns": [], "destination_ports": ["443"] }
                  ] }] },
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;
        var plan = new TerraformPlanParser().Parse(json);

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        var start = html.IndexOf("<section class=\"rule-table\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0, because: "the collection is shown as a rule table");
        var table = html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
        table.Should().Contain("rg-a").And.Contain("rg-b", because: "a moved IP group shows both resource groups");
        table.Should().NotContain("rg-c", because: "a lone IP group is a compact chip whose resource group is in its popover");
        table.Should().Contain("ipg-x, show details");
        html.Should().Contain("<span role=\"img\" aria-label=\"Resource group\" title=\"Resource group\">📁</span>\u00A0rg-c", because: "the popover holds the readable form, its icons named");
        html.Should().NotContain("of subscription", because: "the icons say what the words said");
    }

    /// <summary>
    /// A collection heading's priority known only after apply shows its label: plain on create, as markdown shows it,
    /// and after the removed value on update.
    /// </summary>
    /// <param name="action">The resource action.</param>
    /// <param name="expected">The expected heading markup.</param>
    [Test]
    [Arguments("create", "Network rule collection <code>C</code></strong> — priority <code data-kind=\"unknown\">⏳\u00A0known after apply</code>")]
    [Arguments("update", "— priority <del><code>100</code></del> → <ins><code data-kind=\"unknown\">⏳\u00A0known after apply</code></ins>")]
    public void UnknownHeadingPriority_ShowsItsLabel(string action, string expected)
    {
        var before = action == "create"
            ? "null"
            : """{ "name": "rcg", "priority": 100, "application_rule_collection": [], "nat_rule_collection": [], "network_rule_collection": [{ "name": "C", "priority": 100, "action": "Allow", "rule": [{ "name": "r", "protocols": ["TCP"], "source_addresses": ["10.0.0.1"], "source_ip_groups": [], "destination_addresses": ["10.0.0.2"], "destination_ip_groups": [], "destination_fqdns": [], "destination_ports": ["80"] }] }] }""";
        var json = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_firewall_policy_rule_collection_group.g",
              "mode": "managed",
              "type": "azurerm_firewall_policy_rule_collection_group",
              "name": "g",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["{{action}}"],
                "before": {{before}},
                "after": { "name": "rcg", "priority": 100, "application_rule_collection": [], "nat_rule_collection": [],
                  "network_rule_collection": [{ "name": "C", "action": "Allow", "rule": [
                    { "name": "r", "protocols": ["TCP"], "source_addresses": ["10.0.0.1"], "source_ip_groups": [], "destination_addresses": ["10.0.0.2"], "destination_ip_groups": [], "destination_fqdns": [], "destination_ports": ["80"] }
                  ] }] },
                "after_unknown": { "network_rule_collection": [{ "priority": true }] },
                "before_sensitive": {{(action == "create" ? "false" : "{}")}},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;
        var plan = new TerraformPlanParser().Parse(json);

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        html.Should().Contain(expected);
    }
}
