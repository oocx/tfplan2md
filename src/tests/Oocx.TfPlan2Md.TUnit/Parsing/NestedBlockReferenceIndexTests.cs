using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Parsing;

/// <summary>
/// Tests for the nested-block configuration reference index used for known-after-apply labels in rule cells (F10).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 11).
/// </summary>
public class NestedBlockReferenceIndexTests
{
    private const string Configuration = """
        {
          "root_module": {
            "resources": [
              {
                "address": "azurerm_firewall_policy_rule_collection_group.g",
                "expressions": {
                  "priority": { "constant_value": 100 },
                  "firewall_policy_id": { "references": ["azurerm_firewall_policy.p.id", "azurerm_firewall_policy.p"] },
                  "network_rule_collection": [
                    {
                      "name": { "constant_value": "C-to-D" },
                      "rule": [
                        {
                          "name": { "constant_value": "app-to-sql" },
                          "destination_ip_groups": { "references": ["azurerm_ip_group.new_b.id", "azurerm_ip_group.new_b", "azurerm_ip_group.new_a.id", "azurerm_ip_group.new_a", "azurerm_ip_group.new_b.id"] }
                        },
                        {
                          "name": { "references": ["var.rule_name"] },
                          "destination_ip_groups": { "references": ["azurerm_ip_group.x.id"] }
                        }
                      ]
                    }
                  ]
                }
              }
            ],
            "module_calls": {
              "m": { "module": { "resources": [ { "address": "azurerm_x.y", "expressions": { "block": [ { "name": { "constant_value": "b" }, "v": { "references": ["local.z"] } } ] } } ] } }
            }
          }
        }
        """;

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> Index()
        => ConfigurationReferenceResolver.BuildNestedBlockReferenceIndex(JsonElement.Parse(Configuration));

    [Test]
    public void BuildNestedBlockReferenceIndex_ConstantNames_IndexesKeyedPaths()
    {
        var references = Index()["azurerm_firewall_policy_rule_collection_group.g"];

        references.Should().ContainKey("network_rule_collection[\"C-to-D\"].rule[\"app-to-sql\"].destination_ip_groups");
        references.Should().NotContainKey("firewall_policy_id");
        Index()["module.m.azurerm_x.y"]["block[\"b\"].v"].Should().Equal("module.m.local.z");
    }

    [Test]
    public void BuildNestedBlockReferenceIndex_NonConstantName_SkipsBlock()
    {
        var references = Index()["azurerm_firewall_policy_rule_collection_group.g"];

        references.Keys.Should().ContainSingle();
    }

    [Test]
    public void BuildNestedBlockReferenceIndex_PreservesSourceOrder()
    {
        var references = Index()["azurerm_firewall_policy_rule_collection_group.g"]["network_rule_collection[\"C-to-D\"].rule[\"app-to-sql\"].destination_ip_groups"];

        references.Should().Equal("azurerm_ip_group.new_b.id", "azurerm_ip_group.new_b", "azurerm_ip_group.new_a.id", "azurerm_ip_group.new_a");
    }

    [Test]
    public void BuildNestedBlockReferenceIndex_NoConfiguration_Empty()
        => ConfigurationReferenceResolver.BuildNestedBlockReferenceIndex(null).Should().BeEmpty();
}
