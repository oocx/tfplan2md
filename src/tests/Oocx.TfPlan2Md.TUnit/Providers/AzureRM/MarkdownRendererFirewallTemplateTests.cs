using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureRM;

/// <summary>
/// Rendering tests verifying attribute completeness for <c>azurerm_firewall_network_rule_collection</c>
/// and <c>azurerm_firewall_application_rule_collection</c>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class MarkdownRendererFirewallTemplateTests
{
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that network rule collection rendering preserves top-level collection attributes
    /// (<c>azure_firewall_name</c>, <c>resource_group_name</c>), surfaces Before/After diffs for changed
    /// header scalars (<c>priority</c>), preserves tags/large attributes, and displays uncolumned rule properties.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_FirewallNetworkRule_TopLevelAttrsChangedPriorityAndLargeAttr_Rendered()
    {
        var largeNote = new string('f', 120);
        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_firewall_network_rule_collection.net",
              "mode": "managed",
              "type": "azurerm_firewall_network_rule_collection",
              "name": "net",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["update"],
                "before": {
                  "name": "net-rules",
                  "azure_firewall_name": "fw-prod",
                  "resource_group_name": "rg-firewall",
                  "priority": 100,
                  "action": "Allow",
                  "custom_note": "short-before",
                  "rule": [
                    {
                      "name": "allow-dns",
                      "protocols": ["UDP"],
                      "source_addresses": ["10.0.1.0/24"],
                      "destination_addresses": ["168.63.129.16"],
                      "destination_ports": ["53"],
                      "description": "DNS",
                      "custom_tag": "tier-1"
                    }
                  ]
                },
                "after": {
                  "name": "net-rules",
                  "azure_firewall_name": "fw-prod",
                  "resource_group_name": "rg-firewall",
                  "priority": 200,
                  "action": "Allow",
                  "custom_note": "{{largeNote}}",
                  "rule": [
                    {
                      "name": "allow-dns",
                      "protocols": ["UDP"],
                      "source_addresses": ["10.0.1.0/24"],
                      "destination_addresses": ["168.63.129.16"],
                      "destination_ports": ["53"],
                      "description": "DNS",
                      "custom_tag": "tier-2"
                    }
                  ]
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub);

        markdown.Should().Contain("**Collection:** `net-rules` | **Action:** `✅\u00A0Allow`\n\n| Attribute | Before | After |");
        markdown.Should().Contain("| priority | `100` | `200` |");
        markdown.Should().Contain("Large values: custom_note");
        markdown.Should().Contain(largeNote);
        markdown.Should().Contain("custom_tag: tier-1");
        markdown.Should().Contain("custom_tag: tier-2");

        var withUnchanged = RenderPlan(planJson, RenderTarget.GitHub, showUnchangedValues: true);
        withUnchanged.Should().Contain("| azure_firewall_name | `fw-prod` | `fw-prod` |");
        withUnchanged.Should().Contain("| resource_group_name | `📁\u00A0rg-firewall` | `📁\u00A0rg-firewall` |");
    }

    /// <summary>
    /// Verifies that application rule collection rendering preserves top-level collection attributes and tags,
    /// surfaces uncolumned rule properties, and retains documented >5 FQDN truncation.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_FirewallAppRule_TopLevelAttrsAndExtraRuleProps_Rendered()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_firewall_application_rule_collection.app",
              "mode": "managed",
              "type": "azurerm_firewall_application_rule_collection",
              "name": "app",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "name": "app-rules",
                  "azure_firewall_name": "fw-prod",
                  "resource_group_name": "rg-firewall",
                  "priority": 300,
                  "action": "Allow",
                  "tags": {
                    "owner": "platform"
                  },
                  "rule": [
                    {
                      "name": "allow-web",
                      "description": "Outbound web",
                      "source_addresses": ["10.0.1.0/24"],
                      "target_fqdns": ["a.com", "b.com", "c.com", "d.com", "e.com", "f.com"],
                      "protocols": [{"type": "Https", "port": 443}],
                      "terminate_tls": true
                    }
                  ]
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub);

        markdown.Should().Contain("**Collection:** `app-rules` | **Priority:** `300` | **Action:** `✅\u00A0Allow`\n\n| Attribute | Value |");
        markdown.Should().Contain("| azure_firewall_name | `fw-prod` |");
        markdown.Should().Contain("| resource_group_name | `📁\u00A0rg-firewall` |");
        markdown.Should().Contain("**🏷️\u00A0Tags:**\n `owner: platform`");
        markdown.Should().Contain("terminate_tls: true");
        markdown.Should().Contain("... +3 more", "Feature 158 documented >5 FQDN truncation stays intact");
    }

    /// <summary>
    /// Parses, builds, and renders a Terraform plan JSON with AzureRM provider services.
    /// </summary>
    /// <param name="planJson">Raw Terraform plan JSON.</param>
    /// <param name="target">Target markdown rendering platform.</param>
    /// <param name="showUnchangedValues">Whether unchanged values are shown.</param>
    /// <returns>Rendered markdown report.</returns>
    private string RenderPlan(string planJson, RenderTarget target, bool showUnchangedValues = false)
    {
        var plan = _parser.Parse(planJson);
        var largeValueFormat = target == RenderTarget.AzureDevOps ? LargeValueFormat.InlineDiff : LargeValueFormat.SimpleDiff;
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureRMModule(largeValueFormat, new NullPrincipalMapper()));
        var contributions = providerRegistry.CreateContributionSet();

        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(RenderTarget: target, ShowUnchangedValues: showUnchangedValues),
            new ReportModelBuilderServices(
                ProviderRegistry: providerRegistry,
                ProviderContributions: contributions,
                IconProviderRegistry: contributions.CreateIconProviderRegistry())).Build(plan);

        var renderer = new MarkdownRenderer(
            providerRegistry: providerRegistry,
            providerContributions: contributions,
            valueFormatterRegistry: contributions.CreateValueFormatterRegistry(),
            iconProviderRegistry: contributions.CreateIconProviderRegistry());

        return renderer.Render(model);
    }
}
