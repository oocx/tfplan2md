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
/// Rendering tests verifying attribute completeness for <c>azapi_resource</c>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzApiResourceRendererTests
{
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that <c>azapi_resource</c> create rendering includes unconsumed top-level attributes such as
    /// <c>response_export_values</c>, <c>schema_validation_enabled</c>, <c>locks</c>, top-level large attributes,
    /// inline actions, and <c>AzureScopeParser</c> parent ID summary without malformed adjacent tables.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_AzApiCreateWithResponseExportValuesAndLargeTopLevel_RendersAllAttributes()
    {
        var largeNote = "line-one\nline-two\n" + new string('z', 120);
        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azapi_resource.account",
              "mode": "managed",
              "type": "azapi_resource",
              "name": "account",
              "provider_name": "registry.terraform.io/azure/azapi",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "name": "completeAccount",
                  "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/example-resources",
                  "location": "westeurope",
                  "response_export_values": ["properties.automationHybridServiceUrl"],
                  "schema_validation_enabled": true,
                  "locks": ["parent-lock"],
                  "custom_top_note": "{{largeNote.Replace("\n", "\\n")}}",
                  "tags": {
                    "env": "prod"
                  },
                  "body": {
                    "properties": {
                      "disableLocalAuth": true
                    }
                  }
                },
                "after_unknown": {
                  "id": true
                }
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub);

        markdown.Should().Contain("| parent_id | `example-resources` |");
        markdown.Should().Contain("response_export_values");
        markdown.Should().Contain("properties.automationHybridServiceUrl");
        markdown.Should().Contain("schema_validation_enabled");
        markdown.Should().Contain("locks");
        markdown.Should().Contain("parent-lock");
        markdown.Should().Contain("Large values: custom_top_note");
        markdown.Should().Contain(new string('z', 120));
        markdown.Should().Contain("**🏷️\u00A0Tags:**");
        markdown.Should().Contain("#### Body");
        markdown.Should().Contain("disableLocalAuth");
        markdown.Split("| Attribute | Value |").Length.Should().Be(2, "metadata and extra top-level small attributes merge into one table");
        markdown.Should().NotContain("#### Additional Attributes");
    }

    /// <summary>
    /// Verifies that <c>azapi_resource</c> update rendering surfaces before/after diffs for changed
    /// <c>location</c>, <c>name</c>, <c>parent_id</c>, <c>tags</c>, and extra top-level attributes.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_AzApiUpdateWithChangedMetadataAndTags_RendersBeforeAfterDiff()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azapi_resource.account",
              "mode": "managed",
              "type": "azapi_resource",
              "name": "account",
              "provider_name": "registry.terraform.io/azure/azapi",
              "change": {
                "actions": ["update"],
                "before": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "name": "acct-old",
                  "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg-old",
                  "location": "eastus",
                  "tags": {
                    "env": "staging"
                  },
                  "body": {
                    "properties": {
                      "disableLocalAuth": false
                    }
                  }
                },
                "after": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "name": "acct-new",
                  "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg-new",
                  "location": "westeurope",
                  "tags": {
                    "env": "prod"
                  },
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

        markdown.Should().Contain("acct-old");
        markdown.Should().Contain("acct-new");
        markdown.Should().Contain("eastus");
        markdown.Should().Contain("westeurope");
        markdown.Should().Contain("rg-old");
        markdown.Should().Contain("rg-new");
        markdown.Should().Contain("staging");
        markdown.Should().Contain("prod");
        markdown.Should().Contain("#### Body Changes");
        markdown.Should().Contain("disableLocalAuth");
    }

    /// <summary>
    /// Verifies that <c>azapi_resource</c> update rendering surfaces unchanged body and output values
    /// when <c>--show-unchanged-values</c> is enabled.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_AzApiUpdateWithShowUnchangedValues_IncludesUnchangedBodyAndOutputs()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azapi_resource.account",
              "mode": "managed",
              "type": "azapi_resource",
              "name": "account",
              "provider_name": "registry.terraform.io/azure/azapi",
              "change": {
                "actions": ["update"],
                "before": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "name": "acct",
                  "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg",
                  "location": "eastus",
                  "body": {
                    "properties": {
                      "sku": {
                        "name": "Basic"
                      }
                    }
                  },
                  "output": {
                    "state": "Ok",
                    "serviceUrl": "https://unchanged.azure.com"
                  }
                },
                "after": {
                  "type": "Microsoft.Automation/automationAccounts@2021-06-22",
                  "name": "acct",
                  "parent_id": "/subscriptions/12345678-1234-1234-1234-123456789012/resourceGroups/rg",
                  "location": "eastus",
                  "body": {
                    "properties": {
                      "sku": {
                        "name": "Basic"
                      }
                    }
                  },
                  "output": {
                    "state": "Ok",
                    "serviceUrl": "https://unchanged.azure.com"
                  }
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub, showUnchangedValues: true);

        markdown.Should().Contain("Basic");
        markdown.Should().Contain("Ok");
        markdown.Should().Contain("https://unchanged.azure.com");
    }

    private string RenderPlan(string planJson, RenderTarget target, bool showUnchangedValues = false)
    {
        var plan = _parser.Parse(planJson);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzApiModule());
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
