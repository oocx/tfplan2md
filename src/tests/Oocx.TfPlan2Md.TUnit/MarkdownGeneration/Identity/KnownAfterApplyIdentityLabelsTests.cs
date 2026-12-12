using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests known-after-apply naming: a value known only after apply that references a plan resource with a display
/// identity shows that identity and the reference.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Known-after-apply values).
/// </summary>
public class KnownAfterApplyIdentityLabelsTests
{
    private const string Plan = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "module.ca.msgraph_resource.named_location[0]", "module_address": "module.ca", "mode": "managed",
              "type": "msgraph_resource", "name": "named_location", "index": 0,
              "provider_name": "registry.terraform.io/microsoft/msgraph",
              "change": { "actions": ["create"], "before": null,
                "after": { "url": "identity/conditionalAccess/namedLocations", "body": { "displayName": "Corporate egress" } },
                "after_unknown": { "id": true } }
            },
            {
              "address": "module.ca.msgraph_resource.policy", "module_address": "module.ca", "mode": "managed",
              "type": "msgraph_resource", "name": "policy",
              "provider_name": "registry.terraform.io/microsoft/msgraph",
              "change": { "actions": ["create"], "before": null,
                "after": { "url": "identity/conditionalAccess/policies", "body": { "displayName": "Admins", "conditions": { "locations": { "excludeLocations": null } } } },
                "after_unknown": { "body": { "conditions": { "locations": { "excludeLocations": true } } } } }
            },
            {
              "address": "module.ca.msgraph_resource.per_item", "module_address": "module.ca", "mode": "managed",
              "type": "msgraph_resource", "name": "per_item",
              "provider_name": "registry.terraform.io/microsoft/msgraph",
              "change": { "actions": ["create"], "before": null,
                "after": { "url": "identity/conditionalAccess/policies", "body": { "displayName": "Per item", "conditions": { "locations": { "excludeLocations": null } } } },
                "after_unknown": { "body": { "conditions": { "locations": { "excludeLocations": true } } } } }
            },
            {
              "address": "azurerm_virtual_network.hub", "mode": "managed", "type": "azurerm_virtual_network", "name": "hub",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": { "actions": ["create"], "before": null, "after": { "name": "vnet-hub", "location": "westeurope" }, "after_unknown": { "id": true } }
            },
            {
              "address": "azurerm_subnet.app", "mode": "managed", "type": "azurerm_subnet", "name": "app",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": { "actions": ["create"], "before": null, "after": { "name": "snet-app", "virtual_network_id": null }, "after_unknown": { "virtual_network_id": true } }
            }
          ],
          "configuration": {
            "root_module": {
              "resources": [
                { "address": "azurerm_subnet.app", "mode": "managed", "type": "azurerm_subnet", "name": "app",
                  "expressions": { "virtual_network_id": { "references": ["azurerm_virtual_network.hub.id", "azurerm_virtual_network.hub"] } } }
              ],
              "module_calls": {
                "ca": {
                  "module": {
                    "resources": [
                      { "address": "msgraph_resource.policy", "mode": "managed", "type": "msgraph_resource", "name": "policy",
                        "expressions": { "body": { "references": ["msgraph_resource.named_location[0].id", "msgraph_resource.named_location[0]", "msgraph_resource.named_location"] } } },
                      { "address": "msgraph_resource.per_item", "mode": "managed", "type": "msgraph_resource", "name": "per_item",
                        "expressions": { "body": { "references": ["each.value.location_id", "each.value"] } } }
                    ]
                  }
                }
              }
            }
          }
        }
        """;

    [Test]
    public void Format_ReferenceWithAttribute_NameAndAttributeOfAddress()
    {
        var markdown = RenderWithCliDefaults(Plan, "--hide-metadata").Markdown;

        markdown.Should().Contain(
            "| body.conditions.locations.excludeLocations | `📍 Corporate egress` (known after apply: id of `msgraph_resource.named_location[0]`) |");
    }

    [Test]
    public void Format_ReferenceInRootModule_NameAndAttributeOfAddress()
    {
        var markdown = RenderWithCliDefaults(Plan, "--hide-metadata").Markdown;

        markdown.Should().Contain("`vnet-hub` (known after apply: id of `azurerm_virtual_network.hub`)");
    }

    [Test]
    public void Format_EachValueOrLocalReference_Unchanged()
    {
        var markdown = RenderWithCliDefaults(Plan, "--hide-metadata").Markdown;

        markdown.Should().Contain("`(known after apply: each.value.location_id)`");
    }

    [Test]
    public void Format_ReferencedResourceWithoutIdentity_Unchanged()
    {
        var plan = Plan.Replace("\"body\": { \"displayName\": \"Corporate egress\" }", "\"body\": { }", System.StringComparison.Ordinal);

        var markdown = RenderWithCliDefaults(plan, "--hide-metadata").Markdown;

        markdown.Should().Contain("`(known after apply: module.ca.msgraph_resource.named_location[0])`");
    }

    [Test]
    public void Format_NoResolveGuids_Unchanged()
    {
        var markdown = RenderWithCliDefaults(Plan, "--hide-metadata", "--no-resolve-guids").Markdown;

        markdown.Should().NotContain("Corporate egress` (known after apply");
        markdown.Should().Contain("`(known after apply: module.ca.msgraph_resource.named_location[0])`");
    }

    [Test]
    public void Format_KnownAfterApplyValue_AddsNoLegendRow()
    {
        var markdown = RenderWithCliDefaults(Plan, "--hide-metadata").Markdown;

        markdown.Should().NotContain("| Corporate egress |");
    }

    [Test]
    [Arguments("module.ca.msgraph_resource.policy", "module.ca.")]
    [Arguments("module.a[\"x.y\"].module.b.azurerm_subnet.s", "module.a[\"x.y\"].module.b.")]
    [Arguments("azurerm_subnet.s", "")]
    public void ModulePrefix_Addresses_ReturnsModulePart(string address, string expected)
    {
        Oocx.TfPlan2Md.MarkdownGeneration.Identity.KnownAfterApplyIdentityLabels.ModulePrefix(address).Should().Be(expected);
    }

    /// <summary>
    /// Verifies that two attributes that reference different properties of one resource each name their own property.
    /// </summary>
    [Test]
    public void Format_TwoAttributesReferenceSameResource_EachNamesItsOwnProperty()
    {
        var markdown = RenderSubnet("""
            "virtual_network_id": { "references": ["azurerm_virtual_network.hub.id", "azurerm_virtual_network.hub"] },
            "virtual_network_name": { "references": ["azurerm_virtual_network.hub.display_name", "azurerm_virtual_network.hub"] }
            """);

        markdown.Should().Contain("| virtual_network_id | `vnet-hub` (known after apply: id of `azurerm_virtual_network.hub`) |");
        markdown.Should().Contain("| virtual_network_name | `vnet-hub` (known after apply: display_name of `azurerm_virtual_network.hub`) |");
    }

    /// <summary>
    /// Verifies that a property below another one (<c>identity[0].principal_id</c>) is named in full.
    /// </summary>
    [Test]
    public void Format_NestedPropertyReference_NamesFullPath()
    {
        var markdown = RenderSubnet("""
            "virtual_network_id": { "references": ["azurerm_virtual_network.hub.identity[0].principal_id", "azurerm_virtual_network.hub.identity[0]", "azurerm_virtual_network.hub.identity", "azurerm_virtual_network.hub"] },
            "virtual_network_name": { "references": ["var.name"] }
            """);

        markdown.Should().Contain("| virtual_network_id | `vnet-hub` (known after apply: identity[0].principal_id of `azurerm_virtual_network.hub`) |");
    }

    /// <summary>
    /// Verifies that no property is named when one attribute's expression uses several properties of the resource,
    /// because the configuration does not say which one the value comes from.
    /// </summary>
    [Test]
    public void Format_AttributeReferencesSeveralProperties_NamesResourceOnly()
    {
        var markdown = RenderSubnet("""
            "virtual_network_id": { "references": ["azurerm_virtual_network.hub.id", "azurerm_virtual_network.hub", "azurerm_virtual_network.hub.id_suffix", "azurerm_virtual_network.hub"] },
            "virtual_network_name": { "references": ["var.name"] }
            """);

        markdown.Should().Contain("| virtual_network_id | `vnet-hub` (known after apply: `azurerm_virtual_network.hub`) |");
    }

    /// <summary>
    /// Renders a subnet whose network ID and network name are known after apply, with the given expressions.
    /// </summary>
    private static string RenderSubnet(string expressions)
        => RenderWithCliDefaults(
            $$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "azurerm_virtual_network.hub", "mode": "managed", "type": "azurerm_virtual_network", "name": "hub",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": { "actions": ["create"], "before": null, "after": { "name": "vnet-hub" }, "after_unknown": { "id": true } }
                },
                {
                  "address": "azurerm_subnet.app", "mode": "managed", "type": "azurerm_subnet", "name": "app",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": { "actions": ["create"], "before": null, "after": { "name": "snet-app", "virtual_network_id": null, "virtual_network_name": null }, "after_unknown": { "virtual_network_id": true, "virtual_network_name": true } }
                }
              ],
              "configuration": {
                "root_module": {
                  "resources": [
                    { "address": "azurerm_subnet.app", "mode": "managed", "type": "azurerm_subnet", "name": "app", "expressions": { {{expressions}} } }
                  ]
                }
              }
            }
            """,
            "--hide-metadata").Markdown;
}
