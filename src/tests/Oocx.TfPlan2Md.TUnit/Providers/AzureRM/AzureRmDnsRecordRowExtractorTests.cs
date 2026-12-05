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
/// Unit tests for <see cref="AzureRmDnsRecordRowExtractor"/> verifying full TXT values (>50 chars),
/// <c>target_resource_id</c> alias records, and extra attributes such as <c>tags</c>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzureRmDnsRecordRowExtractorTests
{
    /// <summary>
    /// Verifies that TXT values longer than 50 characters render in full without ellipsis truncation,
    /// alias records render <c>target_resource_id</c>, and uncolumned <c>tags</c> surface cleanly.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void ExtractRow_LongTxtRecordOver50CharsAndAliasRecord_RendersFullValue()
    {
        var (valueFormatterRegistry, iconProviderRegistry) = CreateAzureRmRegistries();
        var extractor = new AzureRmDnsRecordRowExtractor();
        var longTxt = "v=spf1 include:_spf.contoso.com include:spf.protection.outlook.com ~all-suffix-keep-all";

        using var txtDoc = JsonDocument.Parse($$"""
            {
              "_tfplan2md_metadata": { "resource_type": "azurerm_dns_txt_record" },
              "name": "@",
              "zone_name": "contoso.com",
              "ttl": 3600,
              "record": [{ "value": "{{longTxt}}" }],
              "tags": { "owner": "dns-team" }
            }
            """);

        var txtRow = extractor.ExtractRow(txtDoc.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        txtRow["value"].Should().Contain(longTxt);
        txtRow["value"].Should().NotContain("...");
        txtRow["value"].Should().Contain("tags");
        txtRow["value"].Should().Contain("dns-team");

        using var aliasBefore = JsonDocument.Parse("""
            {
              "_tfplan2md_metadata": { "resource_type": "azurerm_dns_a_record" },
              "name": "app",
              "zone_name": "contoso.com",
              "ttl": 300,
              "target_resource_id": "/subscriptions/sub-1/resourceGroups/rg-net/providers/Microsoft.Network/publicIPAddresses/pip-v1"
            }
            """);
        using var aliasAfter = JsonDocument.Parse("""
            {
              "_tfplan2md_metadata": { "resource_type": "azurerm_dns_a_record" },
              "name": "app",
              "zone_name": "contoso.com",
              "ttl": 300,
              "target_resource_id": "/subscriptions/sub-1/resourceGroups/rg-net/providers/Microsoft.Network/publicIPAddresses/pip-v2"
            }
            """);

        var aliasRow = extractor.ExtractRow(aliasBefore.RootElement, "azurerm", valueFormatterRegistry, iconProviderRegistry);
        aliasRow["value"].Should().Contain("pip-v1");

        var aliasDiff = extractor.ExtractDiffRow(
            aliasBefore.RootElement,
            aliasAfter.RootElement,
            "azurerm",
            valueFormatterRegistry,
            iconProviderRegistry,
            LargeValueFormat.SimpleDiff);
        aliasDiff["value"].Should().Contain("pip-v1");
        aliasDiff["value"].Should().Contain("pip-v2");
    }

    private static (ValueFormatterRegistry ValueFormatterRegistry, IconProviderRegistry IconProviderRegistry) CreateAzureRmRegistries()
    {
        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        var contributions = registry.CreateContributionSet();
        return (contributions.CreateValueFormatterRegistry(), contributions.CreateIconProviderRegistry());
    }
}
