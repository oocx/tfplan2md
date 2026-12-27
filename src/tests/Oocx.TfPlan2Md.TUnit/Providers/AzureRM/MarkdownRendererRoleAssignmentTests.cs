using System.Collections.Generic;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureRM;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Tests for role assignment rendering through MarkdownRenderer.
/// These tests use the full pipeline (parser -> builder -> renderer) to verify behavior.
/// </summary>
public class MarkdownRendererRoleAssignmentTests
{
    private readonly TerraformPlanParser _parser = new();

    private static ReportModelBuilder CreateBuilder(IPrincipalMapper principalMapper)
    {
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureRMModule(
            largeValueFormat: LargeValueFormat.InlineDiff,
            principalMapper: principalMapper));
        return new ReportModelBuilder(
            services: new ReportModelBuilderServices(ProviderRegistry: providerRegistry));
    }

    private static MarkdownRenderer CreateRenderer(IPrincipalMapper principalMapper)
    {
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureRMModule(
            largeValueFormat: LargeValueFormat.InlineDiff,
            principalMapper: principalMapper));
        return new MarkdownRenderer(
            providerRegistry: providerRegistry);
    }

    [Test]
    public void Render_RoleAssignment_UsesEnhancedTemplate()
    {
        // Arrange
        var principalMapper = new StubPrincipalMapper();
        var plan = _parser.Parse(File.ReadAllText(DemoPaths.RoleAssignmentsPlanPath));
        var builder = CreateBuilder(principalMapper);
        var model = builder.Build(plan);
        var renderer = CreateRenderer(principalMapper);

        // Act
        var result = renderer.Render(model);

        // Assert
        result.Should().Contain("azurerm_role_assignment");
        result.Should().Contain("create_no_description");
        result.Should().Contain("| Attribute | Value |");
    }

    [Test]
    public void Render_RoleAssignment_WithoutPrincipalMapping_FallsBackToGuid()
    {
        // Arrange - use a mapper that doesn't resolve any principals
        var principalMapper = new NullPrincipalMapper();
        var plan = _parser.Parse(File.ReadAllText(DemoPaths.RoleAssignmentsPlanPath));
        var builder = CreateBuilder(principalMapper);
        var model = builder.Build(plan);
        var renderer = CreateRenderer(principalMapper);

        // Act
        var result = renderer.Render(model);

        // Assert - verify the principal ID is shown as-is when not mapped
        result.Should().Contain("`11111111-1111-1111-1111-111111111111`");
    }

    /// <summary>
    /// Verifies that a non-condition role assignment description exceeding 100 characters renders in Large values
    /// alongside an ABAC Condition section without duplicating the long description before the attribute table.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_LargeNonConditionDescription_RendersInLargeValuesWithoutDuplication()
    {
        const string longDescription = "Grants constrained storage blob data reader access exclusively to approved deployment service principals in the production storage environment for audit compliance.";
        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_role_assignment.large_desc",
              "mode": "managed",
              "type": "azurerm_role_assignment",
              "name": "large_desc",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "scope": "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-app",
                  "role_definition_name": "Role Based Access Control Administrator",
                  "principal_id": "11111111-1111-1111-1111-111111111111",
                  "principal_type": "ServicePrincipal",
                  "description": "{{longDescription}}",
                  "condition": "(\n  @Request[Microsoft.Authorization/roleAssignments:PrincipalType] ForAnyOfAnyValues:StringEqualsIgnoreCase {'ServicePrincipal'}\n)",
                  "condition_version": "2.0"
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var plan = _parser.Parse(planJson);
        var model = CreateBuilder(new NullPrincipalMapper()).Build(plan);
        var markdown = CreateRenderer(new NullPrincipalMapper()).Render(model);

        markdown.Should().Contain("**Condition (ABAC v2.0):**");
        markdown.Should().Contain("Large values: description");
        markdown.Should().NotContain("Large values: description, condition");
        markdown.Should().NotContain("##### **condition:**");
        var occurrences = (markdown.Length - markdown.Replace(longDescription, string.Empty, StringComparison.Ordinal).Length) / longDescription.Length;
        occurrences.Should().Be(1, "the long description should render only once inside Large values");
    }

    /// <summary>
    /// Verifies that extra top-level small nested attributes and multiline large non-condition attributes render via fallback.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_ExtraTopLevelSmallAndLargeAttributes_RenderedViaFallback()
    {
        const string multilineNote = "line-one-approval-ticket\nline-two-reviewer-signoff";
        var planJson = """
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azurerm_role_assignment.extra_attrs",
              "mode": "managed",
              "type": "azurerm_role_assignment",
              "name": "extra_attrs",
              "provider_name": "registry.terraform.io/hashicorp/azurerm",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "scope": "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-app",
                  "role_definition_name": "Reader",
                  "principal_id": "11111111-1111-1111-1111-111111111111",
                  "principal_type": "User",
                  "timeouts": {
                    "create": "30m"
                  },
                  "audit_notes": "line-one-approval-ticket\nline-two-reviewer-signoff"
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var plan = _parser.Parse(planJson);
        var model = CreateBuilder(new NullPrincipalMapper()).Build(plan);
        var markdown = CreateRenderer(new NullPrincipalMapper()).Render(model);

        markdown.Should().Contain("| timeouts.create | `30m` |");
        markdown.Should().Contain("Large values: audit_notes");
        markdown.Should().Contain("line-one-approval-ticket");
        markdown.Should().Contain("line-two-reviewer-signoff");
        _ = multilineNote;
    }

    /// <summary>
    /// Verifies that role assignments composed on <see cref="DefaultResourceRenderer"/> preserve tags badges,
    /// security findings, inline relevant-attribute annotations, and Terraform 1.14 action sections.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_WithTagsFindingsAnnotationsAndActions_PreservesAllCoreSections()
    {
        var changeModel = new ResourceChangeModel
        {
            Address = "azurerm_role_assignment.full_chrome",
            Type = "azurerm_role_assignment",
            Name = "full_chrome",
            ProviderName = "registry.terraform.io/hashicorp/azurerm",
            Action = "replace",
            ActionSymbol = ActionIcons.Replace,
            TagsBadges = "**🏷️\u00A0Tags:** `env: prod`",
            AttributeChanges =
            [
                new AttributeChangeModel { Name = "scope", Before = "/subscriptions/sub-1", After = "/subscriptions/sub-2" },
                new AttributeChangeModel { Name = "principal_id", Before = "1111", After = "2222" }
            ],
            ForcedReplacementAnnotations =
            [
                new ForcedReplacementAnnotation
                {
                    LocalAttribute = "scope",
                    UpstreamResource = "azurerm_resource_group.rg",
                    UpstreamAttributePath = "id",
                    IsChangingInThisPlan = true
                }
            ],
            CodeAnalysisFindings =
            [
                new CodeAnalysisFindingModel
                {
                    Severity = "High",
                    SeverityIcon = "⚠️",
                    SeverityRank = 3,
                    Message = "Overly broad role scope",
                    AttributePath = "scope",
                    ToolName = "Checkov"
                }
            ],
            Actions =
            [
                new ActionInvocationModel
                {
                    Invocation = new ActionInvocation(
                        "action.audit_log.notify",
                        "audit_log",
                        "notify",
                        "registry.terraform.io/hashicorp/example",
                        LifecycleActionTrigger: new LifecycleActionTrigger("azurerm_role_assignment.full_chrome", "AfterCreate"))
                }
            ],
            ResourceChange = new ResourceChange(
                "azurerm_role_assignment.full_chrome",
                null,
                "managed",
                "azurerm_role_assignment",
                "full_chrome",
                "registry.terraform.io/hashicorp/azurerm",
                new Change(
                    ["delete", "create"],
                    System.Text.Json.JsonElement.Parse("""{"scope":"/subscriptions/sub-1","principal_id":"1111","role_definition_name":"Reader","principal_type":"User"}"""),
                    System.Text.Json.JsonElement.Parse("""{"scope":"/subscriptions/sub-2","principal_id":"2222","role_definition_name":"Contributor","principal_type":"User"}""")))
        };

        var markdown = CreateRenderer(new NullPrincipalMapper()).RenderResourceChange(changeModel);

        markdown.Should().NotBeNull();
        markdown.Should().Contain("**🏷️\u00A0Tags:** `env: prod`");
        markdown.Should().Contain("🔒\u00A0Security & Quality Findings");
        markdown.Should().Contain("Overly broad role scope");
        markdown.Should().Contain("azurerm_resource_group.rg");
        markdown.Should().Contain("🎬\u00A0Actions");
        markdown.Should().Contain("action.audit_log.notify");
    }

    private sealed class StubPrincipalMapper : IPrincipalMapper
    {
        private static readonly Dictionary<(string Id, string? Type), string> TypedNames = new()
        {
            [("11111111-1111-1111-1111-111111111111", "User")] = "Jane Doe",
            [("22222222-2222-2222-2222-222222222222", "Group")] = "DevOps Team",
            [("33333333-3333-3333-3333-333333333333", "Group")] = "Security Team",
            [("33333333-3333-3333-3333-333333333333", "User")] = "John Doe"
        };

        private static readonly Dictionary<string, string> Names = new()
        {
            ["11111111-1111-1111-1111-111111111111"] = "Jane Doe",
            ["22222222-2222-2222-2222-222222222222"] = "DevOps Team",
            ["33333333-3333-3333-3333-333333333333"] = "Security Team"
        };

        public string GetPrincipalName(string principalId)
        {
            var name = GetName(principalId);
            return name is null ? principalId : $"{name} [{principalId}]";
        }

        public string? GetName(string principalId)
        {
            return Names.TryGetValue(principalId, out var name) ? name : null;
        }

        public string? GetName(string principalId, string? principalType)
        {
            if (principalType != null && TypedNames.TryGetValue((principalId, principalType), out var typedName))
            {
                return typedName;
            }

            return GetName(principalId);
        }
    }
}
