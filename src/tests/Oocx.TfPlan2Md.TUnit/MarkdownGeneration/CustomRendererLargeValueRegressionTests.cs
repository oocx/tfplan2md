using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzApi;
using Oocx.TfPlan2Md.Providers.AzureAD;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.Providers.MsGraph;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Cross-renderer regression tests verifying that every custom provider resource renderer preserves
/// both multi-line attribute values and single-line values exceeding 100 characters (criterion A5).
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class CustomRendererLargeValueRegressionTests
{
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that every custom renderer across AzureRM, AzureDevOps, AzApi, and MsGraph preserves
    /// both a multi-line attribute value and an over-100-character single-line attribute value.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void AllCustomRenderers_MultilineAndOver100CharAttributes_RenderAllValues()
    {
        var multilineSentinel = "MULTILINE_LINE_ONE\nMULTILINE_LINE_TWO";
        var longSingleLine = "OVER100_" + new string('q', 110);

        var resourceSpecs = new (string Type, string Provider, object After)[]
        {
            (
                "azurerm_role_assignment",
                "registry.terraform.io/hashicorp/azurerm",
                new
                {
                    scope = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-demo",
                    principal_id = "11111111-1111-1111-1111-111111111111",
                    role_definition_name = "Reader",
                    condition = "(\n (\n  !(ActionMatches{'Microsoft.Storage/storageAccounts/read'})\n )\n)",
                    condition_version = "2.0",
                    description = longSingleLine,
                    custom_multiline = multilineSentinel
                }),
            (
                "azurerm_network_security_group",
                "registry.terraform.io/hashicorp/azurerm",
                new
                {
                    name = "nsg-demo",
                    location = "westeurope",
                    resource_group_name = "rg-demo",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    security_rule = new object[]
                    {
                        new { name = "r1", priority = 100, direction = "Inbound", access = "Allow", protocol = "Tcp", source_port_range = "*", destination_port_range = "443", source_address_prefix = "*", destination_address_prefix = "*" }
                    }
                }),
            (
                "azurerm_firewall_network_rule_collection",
                "registry.terraform.io/hashicorp/azurerm",
                new
                {
                    name = "fw-net",
                    priority = 100,
                    action = "Allow",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    rule = new object[]
                    {
                        new { name = "r1", protocols = new[] { "Tcp" }, source_addresses = new[] { "10.0.0.0/24" }, destination_addresses = new[] { "10.1.0.0/24" }, destination_ports = new[] { "443" } }
                    }
                }),
            (
                "azurerm_firewall_application_rule_collection",
                "registry.terraform.io/hashicorp/azurerm",
                new
                {
                    name = "fw-app",
                    priority = 200,
                    action = "Allow",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    rule = new object[]
                    {
                        new { name = "r1", source_addresses = new[] { "10.0.0.0/24" }, target_fqdns = new[] { "example.com" }, protocol = new[] { new { type = "Https", port = 443 } } }
                    }
                }),
            (
                "azuredevops_variable_group",
                "registry.terraform.io/microsoft/azuredevops",
                new
                {
                    name = "vg-demo",
                    description = "demo",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    variable = new object[]
                    {
                        new { name = "V1", value = "ok" }
                    }
                }),
            (
                "azuredevops_build_definition",
                "registry.terraform.io/microsoft/azuredevops",
                new
                {
                    name = "bd-demo",
                    path = "\\CI",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    variable = new object[]
                    {
                        new { name = "V1", value = "ok", is_secret = false, allow_override = true }
                    }
                }),
            (
                "azapi_resource",
                "registry.terraform.io/azure/azapi",
                new
                {
                    type = "Microsoft.Storage/storageAccounts@2023-01-01",
                    name = "stacct",
                    parent_id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-demo",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    body = new { properties = new { kind = "StorageV2" } }
                }),
            (
                "azapi_update_resource",
                "registry.terraform.io/azure/azapi",
                new
                {
                    type = "Microsoft.Storage/storageAccounts@2023-01-01",
                    resource_id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-demo/providers/Microsoft.Storage/storageAccounts/stacct",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    body = new { properties = new { kind = "StorageV2" } }
                }),
            (
                "msgraph_resource",
                "registry.terraform.io/microsoft/msgraph",
                new
                {
                    url = "groups",
                    custom_multiline = multilineSentinel,
                    custom_long = longSingleLine,
                    body = new { displayName = "Group Demo" }
                })
        };

        foreach (var (type, provider, after) in resourceSpecs)
        {
            var planObject = new
            {
                format_version = "1.2",
                terraform_version = "1.14.0",
                resource_changes = new[]
                {
                    new
                    {
                        address = $"{type}.test",
                        mode = "managed",
                        type,
                        name = "test",
                        provider_name = provider,
                        change = new
                        {
                            actions = new[] { "create" },
                            before = (object?)null,
                            after
                        }
                    }
                }
            };

            var markdown = RenderAllProviders(JsonSerializer.Serialize(planObject));

            markdown.Should().Contain("MULTILINE_LINE_ONE", $"multiline line 1 missing for {type}");
            markdown.Should().Contain("MULTILINE_LINE_TWO", $"multiline line 2 missing for {type}");
            markdown.Should().Contain(longSingleLine, $"over-100-char value missing for {type}");
        }
    }

    private string RenderAllProviders(string planJson)
    {
        var plan = _parser.Parse(planJson);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzApiModule());
        providerRegistry.RegisterProvider(new AzureADModule());
        providerRegistry.RegisterProvider(new AzureDevOpsModule());
        providerRegistry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        providerRegistry.RegisterProvider(new MsGraphModule());
        var contributions = providerRegistry.CreateContributionSet();

        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(RenderTarget: RenderTarget.GitHub),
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
