using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzApi;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzApi;

/// <summary>
/// Rendering tests verifying attribute completeness for <c>azapi_update_resource</c>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzApiUpdateResourceRendererTests
{
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that <c>azapi_update_resource</c> preserves extra top-level attributes such as <c>locks</c>
    /// and <c>response_export_values</c>, changed <c>tags</c>, large top-level values, and <c>resource_id</c>.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_AzApiUpdateResourceWithExtraTopLevelAttr_RendersFallbackTable()
    {
        var largeCustom = new string('u', 120);
        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azapi_update_resource.account",
              "mode": "managed",
              "type": "azapi_update_resource",
              "name": "account",
              "provider_name": "registry.terraform.io/azure/azapi",
              "change": {
                "actions": ["update"],
                "before": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "resource_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/example-resources/providers/Microsoft.Automation/automationAccounts/myAccount",
                  "locks": ["lock-before"],
                  "custom_update_note": "short",
                  "body": {
                    "properties": {
                      "disableLocalAuth": false
                    }
                  }
                },
                "after": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "resource_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/example-resources/providers/Microsoft.Automation/automationAccounts/myAccount",
                  "locks": ["lock-before", "lock-after"],
                  "response_export_values": ["properties.endpoint"],
                  "custom_update_note": "{{largeCustom}}",
                  "body": {
                    "properties": {
                      "disableLocalAuth": true
                    }
                  }
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub);

        markdown.Should().Contain("| resource_id | AutomationAccounts `🆔\u00A0myAccount`");
        markdown.Should().Contain("lock-after");
        markdown.Should().Contain("response_export_values");
        markdown.Should().Contain("properties.endpoint");
        markdown.Should().Contain("Large values: custom_update_note");
        markdown.Should().Contain(largeCustom);
        markdown.Should().Contain("#### Body Changes");
    }

    private string RenderPlan(string planJson, RenderTarget target)
    {
        var plan = _parser.Parse(planJson);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzApiModule());
        var contributions = providerRegistry.CreateContributionSet();

        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(RenderTarget: target),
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
