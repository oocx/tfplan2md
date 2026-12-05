using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureRM;

/// <summary>
/// Unit tests for <see cref="AzureRmSubnetRowExtractor"/> and <see cref="AzureRmRouteRowExtractor"/> covering full
/// address prefix lists, delegations with actions, and uncolumned child attributes.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzureRmSubnetRowExtractorTests
{
    /// <summary>
    /// Verifies that subnets with more than two address prefixes, multiple delegations/actions, and uncolumned
    /// attributes (<c>service_endpoints</c>, <c>private_endpoint_network_policies</c>) render completely.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void ExtractRow_MoreThanTwoPrefixesAndExtraAttrs_RendersWithoutTruncation()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmSubnetRowExtractor();
        using var beforeDoc = JsonDocument.Parse("""
            {
              "name": "snet-app",
              "virtual_network_name": "vnet-prod",
              "address_prefixes": ["10.1.0.0/24", "10.2.0.0/24", "10.3.0.0/24"],
              "security_group": "nsg-app",
              "service_endpoints": ["Microsoft.Storage"],
              "private_endpoint_network_policies": "Disabled",
              "delegation": [
                {
                  "name": "del-web",
                  "service_delegation": [
                    {
                      "name": "Microsoft.Web/serverFarms",
                      "actions": ["Microsoft.Network/virtualNetworks/subnets/action"]
                    }
                  ]
                },
                {
                  "name": "del-aci",
                  "service_delegation": [
                    {
                      "name": "Microsoft.ContainerInstance/containerGroups",
                      "actions": ["Microsoft.Network/virtualNetworks/subnets/prepareNetworkPolicies/action"]
                    }
                  ]
                }
              ]
            }
            """);
        using var afterDoc = JsonDocument.Parse("""
            {
              "name": "snet-app",
              "virtual_network_name": "vnet-prod",
              "address_prefixes": ["10.1.0.0/24", "10.2.0.0/24", "10.3.0.0/24", "10.4.0.0/24"],
              "security_group": "nsg-app",
              "service_endpoints": ["Microsoft.Storage", "Microsoft.Sql"],
              "private_endpoint_network_policies": "Enabled",
              "delegation": [
                {
                  "name": "del-web",
                  "service_delegation": [
                    {
                      "name": "Microsoft.Web/serverFarms",
                      "actions": ["Microsoft.Network/virtualNetworks/subnets/action"]
                    }
                  ]
                }
              ]
            }
            """);

        var singleRow = extractor.ExtractRow(beforeDoc.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        singleRow["address_prefixes"].Should().NotContain("3 items");
        singleRow["address_prefixes"].Should().Contain("🌐\u00A010.1.0.0/24");
        singleRow["address_prefixes"].Should().Contain("🌐\u00A010.3.0.0/24");
        singleRow["delegation"].Should().Contain("Microsoft.Web/serverFarms");
        singleRow["delegation"].Should().Contain("Microsoft.ContainerInstance/containerGroups");
        singleRow["delegation"].Should().Contain("Microsoft.Network/virtualNetworks/subnets/action");
        singleRow["delegation"].Should().NotContain("service_endpoints");
        singleRow["delegation"].Should().NotContain("private_endpoint_network_policies");
        singleRow["other"].Should().Contain("service_endpoints");
        singleRow["other"].Should().Contain("Microsoft.Storage");
        singleRow["other"].Should().Contain("private_endpoint_network_policies");

        var diffRow = extractor.ExtractDiffRow(
            beforeDoc.RootElement,
            afterDoc.RootElement,
            "azurerm",
            valueFormatterRegistry,
            iconProviderRegistry,
            LargeValueFormat.SimpleDiff);
        diffRow["address_prefixes"].Should().NotContain("items");
        diffRow["address_prefixes"].Should().Contain("🌐\u00A010.4.0.0/24");
        diffRow["delegation"].Should().NotContain("Microsoft.Sql");
        diffRow["other"].Should().Contain("Microsoft.Sql");
        diffRow["other"].Should().Contain("Disabled");
        diffRow["other"].Should().Contain("Enabled");
    }

    /// <summary>
    /// Verifies that <see cref="AzureRmRouteRowExtractor"/> surfaces extra non-reference route attributes
    /// across single-state and diff extraction while suppressing <c>route_table_name</c>.
    /// </summary>
    [Test]
    public void RouteRowExtractor_ExtraAttributes_SurfacedCleanly()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmRouteRowExtractor();
        using var beforeDoc = JsonDocument.Parse("""
            {
              "name": "to-fw",
              "route_table_name": "rt-main",
              "address_prefix": "0.0.0.0/0",
              "next_hop_type": "VirtualAppliance",
              "next_hop_in_ip_address": "10.0.0.4",
              "has_bgp_override": false
            }
            """);
        using var afterDoc = JsonDocument.Parse("""
            {
              "name": "to-fw",
              "route_table_name": "rt-main",
              "address_prefix": "0.0.0.0/0",
              "next_hop_type": "VirtualAppliance",
              "next_hop_in_ip_address": "10.0.0.4",
              "has_bgp_override": true
            }
            """);

        var row = extractor.ExtractRow(beforeDoc.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        row["next_hop_in_ip_address"].Should().Contain("has_bgp_override: false");
        row["next_hop_in_ip_address"].Should().NotContain("route_table_name");

        var diffRow = extractor.ExtractDiffRow(
            beforeDoc.RootElement,
            afterDoc.RootElement,
            "azurerm",
            valueFormatterRegistry,
            iconProviderRegistry,
            LargeValueFormat.SimpleDiff);
        diffRow["next_hop_in_ip_address"].Should().Contain("has_bgp_override: false");
        diffRow["next_hop_in_ip_address"].Should().Contain("has_bgp_override: true");
    }

    /// <summary>
    /// Verifies that the subnet <c>Other</c> column is shown when subnets carry uncolumned attributes such as
    /// <c>service_endpoints</c>, and omitted when all subnets only populate standard columns.
    /// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
    /// </summary>
    [Test]
    public void VNetSubnetTable_OtherColumn_ShownOnlyWhenUncolumnedAttributesExist()
    {
        const string withoutExtrasPlan = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "azurerm_virtual_network.vnet",
                  "mode": "managed",
                  "type": "azurerm_virtual_network",
                  "name": "vnet",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": {
                    "actions": ["create"],
                    "before": null,
                    "after": {
                      "name": "vnet-clean",
                      "location": "westeurope",
                      "resource_group_name": "rg-net",
                      "address_space": ["10.0.0.0/16"],
                      "subnet": [
                        {
                          "name": "snet-only",
                          "address_prefixes": ["10.0.1.0/24"],
                          "security_group": null,
                          "delegation": []
                        }
                      ]
                    }
                  }
                }
              ]
            }
            """;

        const string withExtrasPlan = """
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {
                  "address": "azurerm_virtual_network.vnet",
                  "mode": "managed",
                  "type": "azurerm_virtual_network",
                  "name": "vnet",
                  "provider_name": "registry.terraform.io/hashicorp/azurerm",
                  "change": {
                    "actions": ["create"],
                    "before": null,
                    "after": {
                      "name": "vnet-extra",
                      "location": "westeurope",
                      "resource_group_name": "rg-net",
                      "address_space": ["10.0.0.0/16"],
                      "subnet": [
                        {
                          "name": "snet-app",
                          "address_prefixes": ["10.0.1.0/24"],
                          "security_group": null,
                          "delegation": [],
                          "service_endpoints": ["Microsoft.Storage"]
                        }
                      ]
                    }
                  }
                }
              ]
            }
            """;

        var cleanMarkdown = RenderAzureRmPlan(withoutExtrasPlan);
        cleanMarkdown.Should().Contain("| Change | Name | Address Prefixes | NSG | Delegation |");
        cleanMarkdown.Should().NotContain("| Other |");

        var extraMarkdown = RenderAzureRmPlan(withExtrasPlan);
        extraMarkdown.Should().Contain("| Change | Name | Address Prefixes | NSG | Delegation | Other |");
        extraMarkdown.Should().Contain("`service_endpoints: [\"Microsoft.Storage\"]`");
    }

    private static string RenderAzureRmPlan(string planJson)
    {
        var plan = new TerraformPlanParser().Parse(planJson);
        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        var contributions = registry.CreateContributionSet();
        var model = new ReportModelBuilder(
            services: new ReportModelBuilderServices(
                MetadataProvider: TestMetadataProvider.Instance,
                ProviderRegistry: registry,
                ProviderContributions: contributions,
                IconProviderRegistry: contributions.CreateIconProviderRegistry())).Build(plan);
        var renderer = new MarkdownRenderer(
            providerRegistry: registry,
            providerContributions: contributions,
            valueFormatterRegistry: contributions.CreateValueFormatterRegistry(),
            iconProviderRegistry: contributions.CreateIconProviderRegistry());
        return renderer.Render(model);
    }

    private static (ValueFormatterRegistry ValueFormatterRegistry, IconProviderRegistry IconProviderRegistry) CreateAzureRmRegistries()
    {
        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        var contributions = registry.CreateContributionSet();
        return (contributions.CreateValueFormatterRegistry(), contributions.CreateIconProviderRegistry());
    }
}
