using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

public class MarkdownRendererNsgTemplateTests
{
    private readonly TerraformPlanParser _parser = new();
    private readonly MarkdownRenderer _renderer = CreateRenderer();

    private static MarkdownRenderer CreateRenderer()
    {
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureRMModule(
            largeValueFormat: LargeValueFormat.InlineDiff,
            principalMapper: new NullPrincipalMapper()));
        return new MarkdownRenderer(
            providerRegistry: providerRegistry);
    }

    private static ReportModelBuilder CreateBuilder(bool showUnchangedValues = false)
    {
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureRMModule(
            largeValueFormat: LargeValueFormat.InlineDiff,
            principalMapper: new NullPrincipalMapper()));
        return new ReportModelBuilder(
            options: new ReportModelBuilderOptions(ShowUnchangedValues: showUnchangedValues),
            services: new ReportModelBuilderServices(ProviderRegistry: providerRegistry));
    }

    private static string Normalize(string markdown)
    {
        var decoded = WebUtility.HtmlDecode(markdown);
        var withoutTags = Regex.Replace(decoded, "<.*?>", string.Empty, RegexOptions.Singleline, TimeSpan.FromSeconds(2));
        var withoutBackticks = withoutTags.Replace("`", string.Empty, StringComparison.Ordinal);
        return Regex.Replace(withoutBackticks, "\\s+", " ", RegexOptions.Singleline, TimeSpan.FromSeconds(2)).Trim();
    }

    private string RenderNsgPlan(bool showUnchangedValues = false)
    {
        var json = File.ReadAllText("TestData/nsg-rule-changes.json");
        var plan = _parser.Parse(json);
        var model = CreateBuilder(showUnchangedValues).Build(plan);

        return _renderer.Render(model);
    }

    [Test]
    public void Render_NsgCreate_ShowsRulesTable()
    {
        var result = RenderNsgPlan();
        var normalized = Normalize(result);

        normalized.Should().Contain("azurerm_network_security_group new");
        // Parent-child framework format: Change, Name, Priority, Direction, Access, Protocol, Source Addresses, Source Ports, Destination Addresses, Destination Ports, Description
        normalized.Should().Contain("| ➕ | 🆔 allow-web-out | 200 | ⬆️ Outbound | ✅ Allow | 🔗 TCP | ✳️ | ✳️ | ✳️ | 🔌 443 | Allow outbound HTTPS |");
        normalized.Should().Contain("| ➕ | 🆔 allow-health | 210 | ⬇️ Inbound | ✅ Allow | 🔗 TCP | 🌐 10.0.20.0/24 | ✳️ | ✳️ | 🔌 15000 | Health probes |");
    }

    [Test]
    public void Render_NsgDelete_ShowsRulesBeingDeleted()
    {
        var result = RenderNsgPlan();
        var normalized = Normalize(result);

        normalized.Should().Contain("azurerm_network_security_group legacy");
        normalized.Should().Contain("Security Rules");
        // Parent-child framework format: Change, Name, Priority, Direction, Access, Protocol, Source Addresses, Source Ports, Destination Addresses, Destination Ports, Description
        normalized.Should().Contain("| ❌ | 🆔 allow-ftp | 300 | ⬇️ Inbound | ✅ Allow | 🔗 TCP | ✳️ | ✳️ | 🌐 10.10.5.0/24 | 🔌 21 | Deprecated FTP |");
    }

    [Test]
    public void Render_NsgUpdate_ShowsSemanticDiff()
    {
        var result = RenderNsgPlan(showUnchangedValues: true);
        var normalized = Normalize(result);

        // Parent-child framework format: Change, Name, Priority, Direction, Access, Protocol, Source Addresses, Source Ports, Destination Addresses, Destination Ports, Description
        normalized.Should().Contain($"| {ActionIcons.Add} | 🆔 allow-https | 100 | ⬇️ Inbound | ✅ Allow | 🔗 TCP | ✳️ | ✳️ | ✳️ | 🔌 443 | Allow HTTPS traffic |");
        normalized.Should().Contain("allow-http");
        normalized.Should().Contain("10.0.2.0/24");
        normalized.Should().Contain($"| {ActionIcons.Delete} | 🆔 allow-ssh | 120");
        normalized.Should().Contain($"| {ActionIcons.Unchanged} | 🆔 allow-dns | 130 | ⬆️ Outbound | ✅ Allow | 🔗 UDP | ✳️ | ✳️ | 🌐 168.63.129.16 | 🔌 53 | Azure DNS |");
    }

    [Test]
    public void Render_NsgUpdate_SortsRulesByPriority()
    {
        var result = RenderNsgPlan(showUnchangedValues: true);
        var normalized = Normalize(result);

        // Parent-child framework groups rules by action type, then sorts by priority within each group
        // Order: Added rules, Unchanged rules, Deleted rules (each sorted by priority)
        var addedHttpsIndex = normalized.IndexOf($"| {ActionIcons.Add} | 🆔 allow-https | 100", StringComparison.Ordinal);
        var addedHttpIndex = normalized.IndexOf($"| {ActionIcons.Add} | 🆔 allow-http | 110", StringComparison.Ordinal);
        var unchangedDnsIndex = normalized.IndexOf($"| {ActionIcons.Unchanged} | 🆔 allow-dns | 130", StringComparison.Ordinal);
        var unchangedMonitoringIndex = normalized.IndexOf($"| {ActionIcons.Unchanged} | 🆔 allow-monitoring | 140", StringComparison.Ordinal);
        var deletedHttpIndex = normalized.IndexOf($"| {ActionIcons.Delete} | 🆔 allow-http | 110", StringComparison.Ordinal);
        var deletedSshIndex = normalized.IndexOf($"| {ActionIcons.Delete} | 🆔 allow-ssh | 120", StringComparison.Ordinal);

        // Verify all rules are found
        addedHttpsIndex.Should().BeGreaterThanOrEqualTo(0);
        addedHttpIndex.Should().BeGreaterThanOrEqualTo(0);
        unchangedDnsIndex.Should().BeGreaterThanOrEqualTo(0);
        unchangedMonitoringIndex.Should().BeGreaterThanOrEqualTo(0);
        deletedHttpIndex.Should().BeGreaterThanOrEqualTo(0);
        deletedSshIndex.Should().BeGreaterThanOrEqualTo(0);

        // Verify grouping: Added rules come first
        addedHttpsIndex.Should().BeLessThan(unchangedDnsIndex, "Added rules should appear before unchanged rules");
        addedHttpIndex.Should().BeLessThan(unchangedDnsIndex, "Added rules should appear before unchanged rules");

        // Within added rules, sorted by priority
        addedHttpsIndex.Should().BeLessThan(addedHttpIndex, "Lower priority numbers should appear first within added rules");

        // Unchanged rules come after added rules
        unchangedDnsIndex.Should().BeLessThan(deletedHttpIndex, "Unchanged rules should appear before deleted rules");
        unchangedMonitoringIndex.Should().BeLessThan(deletedHttpIndex, "Unchanged rules should appear before deleted rules");

        // Within unchanged rules, sorted by priority
        unchangedDnsIndex.Should().BeLessThan(unchangedMonitoringIndex, "Lower priority numbers should appear first within unchanged rules");

        // Deleted rules come last, sorted by priority
        deletedHttpIndex.Should().BeLessThan(deletedSshIndex, "Lower priority numbers should appear first within deleted rules");
    }

    [Test]
    public void Render_NsgUpdate_HandlesSingularAndPluralFields()
    {
        var result = RenderNsgPlan(showUnchangedValues: true);
        var normalized = Normalize(result);

        // Plural addresses take precedence when present
        normalized.Should().Contain("allow-http").And.Contain("10.0.2.0/24");

        // Unchanged rule with plural addresses should render the joined list (condensed format, after Normalize backticks removed)
        // Format: Change, Name, Priority, Direction, Access, Protocol, Source Addresses, Source Ports, Destination Addresses, Destination Ports, Description
        normalized.Should().Contain($"| {ActionIcons.Unchanged} | 🆔 allow-monitoring | 140 | ⬇️ Inbound | ✅ Allow | 🔗 TCP | 🌐 10.0.3.0/24, 🌐 10.0.4.0/24 | ✳️ | 🌐 10.0.10.0/24 | 🔌 443 | Monitoring agents |");

        // Wildcards remain visible
        normalized.Should().Contain($"| {ActionIcons.Add} | 🆔 allow-https | 100 | ⬇️ Inbound | ✅ Allow | 🔗 TCP | ✳️ | ✳️ | ✳️ | 🔌 443 | Allow HTTPS traffic |");
    }

    /// <summary>
    /// Verifies unchanged inline security rules are hidden on update by default (U1).
    /// Related feature: docs/features/158-name-matched-object-lists/specification.md.
    /// </summary>
    [Test]
    public void Render_NsgUpdate_UnchangedRulesHiddenByDefault()
    {
        var normalized = Normalize(RenderNsgPlan());

        normalized.Should().Contain($"| {ActionIcons.Add} | 🆔 allow-https | 100");
        normalized.Should().NotContain("allow-dns");
        normalized.Should().NotContain("allow-monitoring");
        normalized.Should().NotContain($"| {ActionIcons.Unchanged} |");
    }

    /// <summary>
    /// Verifies that an inline NSG renders top-level resource attributes, tags, large values, and actions
    /// alongside the Security Rules table and uncolumned rule attributes.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_NsgWithResourceAttributesTagsAndLargeValues_RendersTopLevelAndRules()
    {
        var longNote = new string('n', 120);
        var json = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_network_security_group.web",
              "mode": "managed",
              "type": "azurerm_network_security_group",
              "name": "web",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "name": "nsg-web",
                  "location": "westeurope",
                  "resource_group_name": "rg-network",
                  "tags": {
                    "env": "prod"
                  },
                  "custom_policy_note": "{{longNote}}",
                  "security_rule": [
                    {
                      "name": "allow-app",
                      "priority": 100,
                      "direction": "Inbound",
                      "access": "Allow",
                      "protocol": "Tcp",
                      "source_port_range": "*",
                      "destination_port_ranges": ["80", "443", "8080"],
                      "source_address_prefixes": ["10.1.0.0/24", "10.2.0.0/24", "10.3.0.0/24"],
                      "destination_address_prefix": "*",
                      "source_application_security_group_ids": ["/subscriptions/sub-1/resourceGroups/rg-network/providers/Microsoft.Network/applicationSecurityGroups/asg-web"],
                      "description": "Allow web traffic"
                    }
                  ]
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var plan = _parser.Parse(json);
        var model = CreateBuilder().Build(plan);
        var result = _renderer.Render(model);

        result.Should().Contain("| location | `🌍\u00A0westeurope` |");
        result.Should().Contain("| name | `🆔\u00A0nsg-web` |");
        result.Should().Contain("| resource_group_name | `📁\u00A0rg-network` |");
        result.Should().Contain("**🏷️\u00A0Tags:**");
        result.Should().Contain("Large values: custom_policy_note");
        result.Should().Contain(longNote);
        result.Should().Contain("#### Security Rules");
        result.Should().Contain("🌐\u00A010.3.0.0/24");
        result.Should().Contain("`🔌\u00A080`, `🔌\u00A0443`, `🔌\u00A08080`");
        result.Should().Contain("source_application_security_group_ids");
    }
}
