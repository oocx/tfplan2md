using System;
using System.Collections.Generic;
using System.Linq;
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
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Regression tests for Terraform <c>forget</c> action rendering (<c>removed</c> block with <c>destroy = false</c>).
/// Related issue: docs/issues/155-forget-action-rendering/analysis.md.
/// </summary>
public class ForgetActionRenderingTests
{
    private const string Nbsp = "\u00A0";
    private const string ForgetIcon = "⏏️";
    private static readonly string ForgetCallout = $"> {ForgetIcon}{Nbsp}This resource will no longer be managed by Terraform, but will not be destroyed.";

    [Test]
    public void Render_ForgetAction_TerraformData_RendersDistinctForgetRowAndCalloutAndSingleValueTable()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.15.5",
          "resource_changes": [
            {
              "address": "terraform_data.example",
              "mode": "managed",
              "type": "terraform_data",
              "name": "example",
              "provider_name": "terraform.io/builtin/terraform",
              "change": {
                "actions": ["forget"],
                "before": {
                  "id": "abc-123",
                  "input": "keep me",
                  "output": "keep me"
                },
                "after": null,
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              },
              "action_reason": "delete_because_no_resource_config"
            }
          ]
        }
        """;

        var plan = new TerraformPlanParser().Parse(planJson);
        var (builder, renderer) = CreatePipeline();
        var model = builder.Build(plan);
        var markdown = renderer.Render(model);

        markdown.Should().Contain($"| {ForgetIcon}{Nbsp}Forget | 1 | 1 terraform_data |");
        markdown.Should().Contain("| **Total** | **1** | |");
        markdown.Should().NotContain("Destroy");
        markdown.Should().NotContain(ActionIcons.Delete);

        markdown.Should().Contain($"<summary>{ForgetIcon}{Nbsp}terraform_data <b><code>example</code></b> — *Removed from state*</summary>");
        markdown.Should().Contain(ForgetCallout);

        markdown.Should().Contain("| Attribute | Value |");
        markdown.Should().NotContain("| Attribute | Before | After |");
        markdown.Should().Contain("`keep me`");
        markdown.Should().NotContain("| - |");
    }

    [Test]
    public void Render_MixedCreateDeleteForget_CountsDestroyAndForgetSeparately()
    {
        var plan = new TerraformPlan(
            "1.2",
            "1.15.5",
            [
                CreateResourceChange("null_resource.added", "null_resource", "added", [TerraformActions.Create], afterJson: "{\"id\":\"1\"}"),
                CreateResourceChange("null_resource.destroyed", "null_resource", "destroyed", [TerraformActions.Delete], beforeJson: "{\"id\":\"2\"}"),
                CreateResourceChange("null_resource.forgotten", "null_resource", "forgotten", [TerraformActions.Forget], beforeJson: "{\"id\":\"3\"}")
            ]);

        var (builder, renderer) = CreatePipeline();
        var model = builder.Build(plan);
        var markdown = renderer.Render(model);

        model.Summary.ToAdd.Count.Should().Be(1);
        model.Summary.ToDestroy.Count.Should().Be(1);
        model.Summary.ToForget.Count.Should().Be(1);
        model.Summary.Total.Should().Be(3);

        markdown.Should().Contain($"| {ActionIcons.Add}{Nbsp}Add | 1 |");
        markdown.Should().Contain($"| {ActionIcons.Delete}{Nbsp}Destroy | 1 |");
        markdown.Should().Contain($"| {ForgetIcon}{Nbsp}Forget | 1 |");
        markdown.Should().Contain("| **Total** | **3** | |");
    }

    [Test]
    public void Render_ForgetAction_SummaryTemplate_RendersForgetRow()
    {
        var plan = new TerraformPlan(
            "1.2",
            "1.15.5",
            [
                CreateResourceChange("terraform_data.example", "terraform_data", "example", [TerraformActions.Forget], beforeJson: "{\"input\":\"keep me\"}")
            ]);

        var (builder, renderer) = CreatePipeline();
        var model = builder.Build(plan);
        var markdown = renderer.Render(model, "summary");

        markdown.Should().Contain($"| {ForgetIcon}{Nbsp}Forget | 1 | 1 terraform_data |");
        markdown.Should().Contain("| Total | 1 | |");
        markdown.Should().NotContain("Destroy");
    }

    [Test]
    public void Render_ForgetAction_ResourceWithTagsAndIdentity_UsesBeforeState()
    {
        const string beforeJson = """
        {
          "name": "stkeepme01",
          "resource_group_name": "rg-keep",
          "location": "westeurope",
          "tags": {
            "env": "prod"
          }
        }
        """;

        var plan = new TerraformPlan(
            "1.2",
            "1.15.5",
            [
                CreateResourceChange(
                    "azurerm_storage_account.keep",
                    "azurerm_storage_account",
                    "keep",
                    [TerraformActions.Forget],
                    beforeJson: beforeJson,
                    providerName: "registry.terraform.io/hashicorp/azurerm")
            ]);

        var (builder, renderer) = CreatePipeline();
        var model = builder.Build(plan);
        var markdown = renderer.Render(model);

        markdown.Should().Contain($"{ForgetIcon}{Nbsp}azurerm_storage_account <b><code>keep</code></b> — *Removed from state*");
        markdown.Should().Contain("stkeepme01");
        markdown.Should().Contain("rg-keep");
        markdown.Should().Contain($"**🏷️{Nbsp}Tags:**");
        markdown.Should().Contain("`env: prod`");
        markdown.Should().Contain(ForgetCallout);
        markdown.Should().NotContain(ActionIcons.Delete);
    }

    [Test]
    public void Render_ForgetAction_ProviderRenderers_RenderCalloutAndBeforeStateWithoutDeleteMarkers()
    {
        var changes = new List<ResourceChange>
        {
            CreateResourceChange(
                "azurerm_role_assignment.keep",
                "azurerm_role_assignment",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "scope": "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-keep",
                  "role_definition_id": "/providers/Microsoft.Authorization/roleDefinitions/acdd72a7-3385-48ef-bd42-f606fba81ae7",
                  "principal_id": "11111111-1111-1111-1111-111111111111",
                  "principal_type": "ServicePrincipal"
                }
                """,
                providerName: "registry.terraform.io/hashicorp/azurerm"),
            CreateResourceChange(
                "azurerm_network_security_group.keep",
                "azurerm_network_security_group",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "name": "nsg-keep",
                  "security_rule": [
                    {
                      "name": "allow-https",
                      "priority": 100,
                      "direction": "Inbound",
                      "access": "Allow",
                      "protocol": "Tcp",
                      "source_port_range": "*",
                      "destination_port_range": "443",
                      "source_address_prefix": "*",
                      "destination_address_prefix": "*"
                    }
                  ]
                }
                """,
                providerName: "registry.terraform.io/hashicorp/azurerm"),
            CreateResourceChange(
                "azurerm_firewall_network_rule_collection.keep",
                "azurerm_firewall_network_rule_collection",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "name": "fw-net-keep",
                  "priority": 200,
                  "action": "Allow",
                  "rule": [
                    {
                      "name": "allow-dns",
                      "protocols": ["UDP"],
                      "source_addresses": ["10.0.0.0/24"],
                      "destination_addresses": ["1.1.1.1"],
                      "destination_ports": ["53"],
                      "description": "DNS"
                    }
                  ]
                }
                """,
                providerName: "registry.terraform.io/hashicorp/azurerm"),
            CreateResourceChange(
                "azurerm_firewall_application_rule_collection.keep",
                "azurerm_firewall_application_rule_collection",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "name": "fw-app-keep",
                  "priority": 300,
                  "action": "Allow",
                  "rule": [
                    {
                      "name": "allow-web",
                      "source_addresses": ["10.0.0.0/24"],
                      "target_fqdns": ["example.com"],
                      "protocol": [{ "port": 443, "type": "Https" }]
                    }
                  ]
                }
                """,
                providerName: "registry.terraform.io/hashicorp/azurerm"),
            CreateResourceChange(
                "azapi_resource.keep",
                "azapi_resource",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "name": "api-keep",
                  "type": "Microsoft.Storage/storageAccounts@2023-01-01",
                  "parent_id": "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-keep",
                  "body": { "properties": { "accessTier": "Hot" } }
                }
                """,
                providerName: "registry.terraform.io/azure/azapi"),
            CreateResourceChange(
                "azuredevops_variable_group.keep",
                "azuredevops_variable_group",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "name": "vg-keep",
                  "description": "Shared variables",
                  "variable": [
                    { "name": "ENV", "value": "prod" }
                  ]
                }
                """,
                providerName: "registry.terraform.io/microsoft/azuredevops"),
            CreateResourceChange(
                "azuredevops_build_definition.keep",
                "azuredevops_build_definition",
                "keep",
                [TerraformActions.Forget],
                beforeJson: """
                {
                  "name": "ci-keep",
                  "path": "\\Pipelines",
                  "variable": [
                    { "name": "BUILD_CFG", "value": "Release", "is_secret": false, "allow_override": false }
                  ]
                }
                """,
                providerName: "registry.terraform.io/microsoft/azuredevops")
        };

        var plan = new TerraformPlan("1.2", "1.15.5", changes);
        var (builder, renderer) = CreatePipeline();
        var model = builder.Build(plan);
        var markdown = renderer.Render(model);

        markdown.Should().NotContain("(being deleted)");
        markdown.Should().NotContain("Destroy");
        markdown.Should().NotContain($"| {ActionIcons.Delete} |");
        markdown.Should().NotContain($"<summary>{ActionIcons.Delete}");
        markdown.Should().Contain("Rules (removed from state)");
        markdown.Should().Contain("Body (removed from state)");
        markdown.Should().Contain("Variables (removed from state)");
        markdown.Should().Contain("allow-https");
        markdown.Should().Contain("allow-dns");
        markdown.Should().Contain("allow-web");
        markdown.Should().Contain("Hot");
        markdown.Should().Contain("ENV");
        markdown.Should().Contain("BUILD_CFG");

        var calloutCount = markdown.Split(ForgetCallout, StringSplitOptions.None).Length - 1;
        calloutCount.Should().Be(changes.Count);
    }

    [Test]
    public void Build_ForgetAction_InlineChildren_UseForgetIconNotDelete()
    {
        const string beforeJson = """
        {
          "name": "vnet-keep",
          "address_space": ["10.0.0.0/16"],
          "subnet": [
            {
              "name": "snet-keep",
              "address_prefixes": ["10.0.1.0/24"]
            }
          ]
        }
        """;

        var plan = new TerraformPlan(
            "1.2",
            "1.15.5",
            [
                CreateResourceChange(
                    "azurerm_virtual_network.keep",
                    "azurerm_virtual_network",
                    "keep",
                    [TerraformActions.Forget],
                    beforeJson: beforeJson,
                    providerName: "registry.terraform.io/hashicorp/azurerm")
            ]);

        var (builder, _) = CreatePipeline();
        var model = builder.Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        var row = change.ChildResourceGroups.SelectMany(g => g.Rows).Should().ContainSingle().Subject;
        row.ChangeIndicator.Should().Be(ForgetIcon);
        row.ChangeIndicator.Should().NotBe(ActionIcons.Delete);
    }

    [Test]
    public void Build_ForgetAction_DoesNotReceiveForcedReplacementAnnotations()
    {
        const string planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.15.5",
          "relevant_attributes": [
            {
              "resource": "azurerm_resource_group.rg",
              "attribute": ["name"]
            }
          ],
          "resource_changes": [
            {
              "address": "azurerm_storage_account.keep",
              "mode": "managed",
              "type": "azurerm_storage_account",
              "name": "keep",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["forget"],
                "before": {
                  "name": "stkeepme01",
                  "resource_group_name": "rg-keep"
                },
                "after": null,
                "after_unknown": {},
                "before_sensitive": {},
                "after_sensitive": {}
              }
            }
          ]
        }
        """;

        var plan = new TerraformPlanParser().Parse(planJson);
        var (builder, _) = CreatePipeline();
        var model = builder.Build(plan);

        var change = model.Changes.Should().ContainSingle().Subject;
        change.ForcedReplacementAnnotations.Should().BeEmpty();
        change.DependsOnAnnotations.Should().BeEmpty();
        model.RelevantAttributes.Should().ContainSingle();
    }

    private static (ReportModelBuilder Builder, MarkdownRenderer Renderer) CreatePipeline()
    {
        var registry = new ProviderRegistry();
        registry.RegisterProvider(new AzureRMModule(LargeValueFormat.SimpleDiff, new NullPrincipalMapper()));
        registry.RegisterProvider(new AzApiModule());
        registry.RegisterProvider(new AzureDevOpsModule());
        registry.RegisterProvider(new AzureADModule());
        registry.RegisterProvider(new MsGraphModule());

        var contributions = registry.CreateContributionSet();
        var builder = new ReportModelBuilder(
            services: new ReportModelBuilderServices(
                MetadataProvider: TestMetadataProvider.Instance,
                ProviderRegistry: registry,
                ProviderContributions: contributions));
        var renderer = new MarkdownRenderer(providerRegistry: registry, providerContributions: contributions);
        return (builder, renderer);
    }

    private static ResourceChange CreateResourceChange(
        string address,
        string type,
        string name,
        IReadOnlyList<string> actions,
        string? beforeJson = null,
        string? afterJson = null,
        string providerName = "registry.terraform.io/hashicorp/null")
    {
        return new ResourceChange(
            address,
            null,
            "managed",
            type,
            name,
            providerName,
            new Change(actions, before: ParseJson(beforeJson), after: ParseJson(afterJson)));
    }

    private static JsonElement? ParseJson(string? json)
    {
        if (json is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
