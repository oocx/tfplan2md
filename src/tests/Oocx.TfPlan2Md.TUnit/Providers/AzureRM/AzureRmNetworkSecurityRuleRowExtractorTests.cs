using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Providers.AzureRM.Models;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureRM;

/// <summary>
/// Unit tests for <see cref="AzureRmNetworkSecurityRuleRowExtractor"/> covering multi-address lists,
/// port ranges, inline diffs, and uncolumned rule attributes.
/// Related issues: https://github.com/oocx/tfplan2md/issues/666, https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzureRmNetworkSecurityRuleRowExtractorTests
{
    /// <summary>
    /// Verifies that 7 source address prefixes (including CIDR blocks, wildcard, and service tag) all render
    /// cleanly instead of truncating to "✳️ 7 items".
    /// Related issue: https://github.com/oocx/tfplan2md/issues/666.
    /// </summary>
    [Test]
    public void ExtractRow_SevenAddressPrefixes_RendersAllWithGlobeIcon()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmNetworkSecurityRuleRowExtractor();
        using var doc = JsonDocument.Parse("""
            {
              "name": "multi-cidr",
              "priority": 100,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_address_prefixes": [
                "10.1.0.0/24",
                "10.2.0.0/24",
                "10.3.0.0/24",
                "10.4.0.0/24",
                "10.5.0.0/24",
                "CorpNetPublic",
                "*"
              ],
              "source_port_range": "*",
              "destination_address_prefix": "*",
              "destination_port_range": "443",
              "description": "Multi CIDR rule"
            }
            """);

        var row = extractor.ExtractRow(doc.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        var formattedCell = MarkdownHelpers.FormatChildValue(row["source_addresses"]);

        formattedCell.Should().NotContain("7 items");
        formattedCell.Should().Contain("`🌐\u00A010.1.0.0/24`");
        formattedCell.Should().Contain("`🌐\u00A010.5.0.0/24`");
        formattedCell.Should().Contain("`CorpNetPublic`");
        formattedCell.Should().Contain("`✳️`");
    }

    /// <summary>
    /// Verifies that updating multi-entry NSG address lists produces inline before/after diffs with actual addresses.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/666.
    /// </summary>
    [Test]
    public void ExtractDiffRow_MultiAddressPrefixChange_RendersInlineDiffs()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmNetworkSecurityRuleRowExtractor();
        using var beforeDoc = JsonDocument.Parse("""
            {
              "name": "multi-cidr",
              "priority": 100,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_address_prefixes": ["10.1.0.0/24", "10.2.0.0/24", "10.3.0.0/24"],
              "source_port_range": "*",
              "destination_address_prefix": "*",
              "destination_port_range": "443",
              "description": "Before"
            }
            """);
        using var afterDoc = JsonDocument.Parse("""
            {
              "name": "multi-cidr",
              "priority": 100,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_address_prefixes": ["10.1.0.0/24", "10.2.0.0/24", "10.3.0.0/24", "10.4.0.0/24"],
              "source_port_range": "*",
              "destination_address_prefix": "*",
              "destination_port_range": "443",
              "description": "After"
            }
            """);

        var row = extractor.ExtractDiffRow(
            beforeDoc.RootElement,
            afterDoc.RootElement,
            "azurerm",
            valueFormatterRegistry,
            iconProviderRegistry,
            LargeValueFormat.SimpleDiff);

        row["source_addresses"].Should().NotContain("items");
        row["source_addresses"].Should().Contain("🌐\u00A010.3.0.0/24");
        row["source_addresses"].Should().Contain("🌐\u00A010.4.0.0/24");
    }

    /// <summary>
    /// Verifies that more than two port ranges render completely rather than truncating to "✳️ N ranges".
    /// Related issue: https://github.com/oocx/tfplan2md/issues/666.
    /// </summary>
    [Test]
    public void ExtractRow_MoreThanTwoPortRanges_RendersAllPortRanges()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmNetworkSecurityRuleRowExtractor();
        using var doc = JsonDocument.Parse("""
            {
              "name": "multi-ports",
              "priority": 110,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_address_prefix": "*",
              "source_port_range": "*",
              "destination_address_prefix": "*",
              "destination_port_ranges": ["80", "443", "8080-8090"],
              "description": "Web ports"
            }
            """);

        var row = extractor.ExtractRow(doc.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        var formattedCell = MarkdownHelpers.FormatChildValue(row["destination_ports"]);

        row["destination_ports"].Should().NotContain("ranges");
        formattedCell.Should().Be("`🔌\u00A080`, `🔌\u00A0443`, `🔌\u00A08080-8090`");
    }

    /// <summary>
    /// Verifies that updated multi-port rules format port lists item by item with 🔌 icons on both before and after lines.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/666.
    /// </summary>
    [Test]
    public void ExtractDiffRow_MultiPortRangeChange_RendersItemByItemWithPlugIcon()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmNetworkSecurityRuleRowExtractor();
        using var beforeDoc = JsonDocument.Parse("""
            {
              "name": "multi-ports",
              "priority": 110,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_address_prefix": "*",
              "source_port_range": "*",
              "destination_address_prefix": "*",
              "destination_port_ranges": ["8443"],
              "description": "Web ports"
            }
            """);
        using var afterDoc = JsonDocument.Parse("""
            {
              "name": "multi-ports",
              "priority": 110,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_address_prefix": "*",
              "source_port_range": "*",
              "destination_address_prefix": "*",
              "destination_port_ranges": ["8443", "9443"],
              "description": "Web ports"
            }
            """);

        var diffRow = extractor.ExtractDiffRow(
            beforeDoc.RootElement,
            afterDoc.RootElement,
            "azurerm",
            valueFormatterRegistry,
            iconProviderRegistry,
            LargeValueFormat.SimpleDiff);

        diffRow["destination_ports"].Should().Be("- 🔌\u00A08443<br>+ 🔌\u00A08443, 🔌\u00A09443");
    }

    /// <summary>
    /// Verifies that uncolumned security rule attributes such as ASG ID lists surface in the Description cell
    /// across both single-state extraction and before/after diffs.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void ExtractRowAndDiffRow_UncolumnedAsgAttributes_SurfacedInDescription()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmNetworkSecurityRuleRowExtractor();
        using var beforeDoc = JsonDocument.Parse("""
            {
              "name": "asg-rule",
              "priority": 120,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_port_range": "*",
              "destination_port_range": "443",
              "source_application_security_group_ids": ["asg-web-v1"],
              "destination_application_security_group_ids": ["asg-api"],
              "description": "ASG traffic"
            }
            """);
        using var afterDoc = JsonDocument.Parse("""
            {
              "name": "asg-rule",
              "priority": 120,
              "direction": "Inbound",
              "access": "Allow",
              "protocol": "Tcp",
              "source_port_range": "*",
              "destination_port_range": "443",
              "source_application_security_group_ids": ["asg-web-v2"],
              "destination_application_security_group_ids": ["asg-api"],
              "description": "ASG traffic"
            }
            """);

        var singleRow = extractor.ExtractRow(beforeDoc.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        singleRow["description"].Should().Contain("source_application_security_group_ids");
        singleRow["description"].Should().Contain("asg-web-v1");
        singleRow["description"].Should().Contain("destination_application_security_group_ids");
        singleRow["description"].Should().Contain("asg-api");

        var diffRow = extractor.ExtractDiffRow(
            beforeDoc.RootElement,
            afterDoc.RootElement,
            "azurerm",
            valueFormatterRegistry,
            iconProviderRegistry,
            LargeValueFormat.SimpleDiff);
        diffRow["description"].Should().Contain("source_application_security_group_ids");
        diffRow["description"].Should().Contain("asg-web-v1");
        diffRow["description"].Should().Contain("asg-web-v2");
    }

    /// <summary>
    /// Creates AzureRM value formatter and icon provider registries matching CLI defaults.
    /// </summary>
    /// <returns>Tuple of value formatter and icon provider registries.</returns>
    private static (ValueFormatterRegistry ValueFormatterRegistry, IconProviderRegistry IconProviderRegistry) CreateAzureRmRegistries()
    {
        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        var contributions = registry.CreateContributionSet();
        return (contributions.CreateValueFormatterRegistry(), contributions.CreateIconProviderRegistry());
    }
}
