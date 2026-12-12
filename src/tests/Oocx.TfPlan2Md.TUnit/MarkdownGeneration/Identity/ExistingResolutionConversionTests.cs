using System;
using System.IO;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests that the resolutions tfplan2md had before feature 147 render R3 (name only in the cell, identifier in the
/// legend) through the real CLI composition, and keep their legacy text with <c>--no-resolve-guids</c>.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Tasks 9 to 11).
/// </summary>
public class ExistingResolutionConversionTests
{
    private const string TenantId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";
    private const string SubscriptionId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string UserId = "9b2c4d6e-8f01-4a23-b456-7890abcdef12";
    private const string ProjectId = "16fd2706-8baf-433b-82eb-8c7fada847da";
    private const string ReaderRoleId = "acdd72a7-3385-48ef-bd42-f606fba81ae7";
    private const string RepositoryId = "2c8e4a1f-6b3d-4e5f-9a7c-0d1e2f3a4b5c";

    private const string Mapping = $$"""
        {
          "users": { "{{UserId}}": "Jane Doe" },
          "tenants": [ { "id": "{{TenantId}}", "displayName": "Contoso" } ],
          "subscriptions": [ { "id": "{{SubscriptionId}}", "displayName": "Production" } ],
          "managementGroups": [ { "id": "mg-platform", "displayName": "Platform" } ],
          "roles": [ { "id": "11112222-3333-4444-8555-666677778888", "displayName": "Custom Deployer" } ],
          "azdoProjects": { "{{ProjectId}}": "Infrastructure" },
          "azdoRepositories": { "{{RepositoryId}}": "Infrastructure-Platform" }
        }
        """;

    [Test]
    public void Render_TenantIdAttribute_NameOnlyWithMappingLegendRow()
    {
        var markdown = RenderAzureRm("azurerm_key_vault", $$"""{"name":"kv","tenant_id":"{{TenantId}}"}""");

        markdown.Should().Contain("| tenant_id | `🏢\u00A0Contoso` |");
        markdown.Should().Contain($"| Contoso | `{TenantId}` | mapping: tenants |");
    }

    [Test]
    public void Render_SubscriptionIdAttribute_NameOnlyWithMappingLegendRow()
    {
        var markdown = RenderAzureRm("azurerm_subscription_policy_assignment", $$"""{"name":"p","subscription_id":"{{SubscriptionId}}"}""");

        markdown.Should().Contain("`🔑\u00A0Production`");
        markdown.Should().Contain($"| Production | `{SubscriptionId}` | mapping: subscriptions |");
    }

    [Test]
    public void Render_ManagementGroupIdAttribute_LabelKeptWithLegendRow()
    {
        var markdown = RenderAzureRm("azurerm_management_group_policy_assignment", """{"name":"p","management_group_id":"mg-platform"}""");

        markdown.Should().Contain("Platform");
        markdown.Should().Contain("| Platform | `mg-platform` | mapping: managementGroups |");
    }

    [Test]
    public void Render_RoleAssignment_PrincipalRoleAndScopeNameOnly()
    {
        var markdown = RenderAzureRm(
            "azurerm_role_assignment",
            $$"""{"scope":"/subscriptions/{{SubscriptionId}}/resourceGroups/rg-app","role_definition_id":"/subscriptions/{{SubscriptionId}}/providers/Microsoft.Authorization/roleDefinitions/{{ReaderRoleId}}","principal_id":"{{UserId}}","principal_type":"User"}""");

        markdown.Should().Contain("| principal_id | `👤\u00A0Jane Doe` |");
        markdown.Should().Contain("| role_definition_id | `🛡️\u00A0Reader` |");
        markdown.Should().Contain("in subscription `🔑\u00A0Production` |");
        markdown.Should().Contain($"| Jane Doe | `{UserId}` | mapping: users |");
        markdown.Should().Contain($"| Reader | `{ReaderRoleId}` | built-in |");
        markdown.Should().Contain($"| Production | `{SubscriptionId}` | mapping: subscriptions |");
    }

    [Test]
    public void Render_AzureDevOpsProjectId_NameOnlyWithMappingLegendRow()
    {
        var markdown = Render(
            "azuredevops_git_repository",
            $$"""{"name":"infra","project_id":"{{ProjectId}}"}""",
            "registry.terraform.io/microsoft/azuredevops");

        markdown.Should().Contain("Infrastructure`");
        markdown.Should().NotContain($"Infrastructure ({ProjectId})");
        markdown.Should().Contain($"| Infrastructure | `{ProjectId}` | mapping: azdoProjects |");
    }

    [Test]
    public void Render_BuildDefinitionRepositoryTable_NameOnlyWithMappingLegendRow()
    {
        var markdown = Render(
            "azuredevops_build_definition",
            $$"""{"name":"ci","project_id":"{{ProjectId}}","repository":[{"repo_type":"TfsGit","repo_id":"{{RepositoryId}}","branch_name":"refs/heads/main","yml_path":"azure-pipelines.yml"}]}""",
            "registry.terraform.io/microsoft/azuredevops");

        markdown.Should().Contain("| `TfsGit` | `🗃️\u00A0Infrastructure-Platform` |");
        markdown.Should().NotContain($"Infrastructure-Platform ({RepositoryId})");
        markdown.Should().Contain($"| Infrastructure-Platform | `{RepositoryId}` | mapping: azdoRepositories |");
    }

    [Test]
    public void Render_NoResolveGuids_BuildDefinitionRepositoryKeepsLegacyText()
    {
        var markdown = Render(
            "azuredevops_build_definition",
            $$"""{"name":"ci","repository":[{"repo_type":"TfsGit","repo_id":"{{RepositoryId}}","branch_name":"refs/heads/main","yml_path":"azure-pipelines.yml"}]}""",
            "registry.terraform.io/microsoft/azuredevops",
            "--no-resolve-guids");

        markdown.Should().Contain($"Infrastructure-Platform ({RepositoryId})");
        markdown.Should().NotContain("🆔\u00A0Identifiers");
    }

    [Test]
    public void Render_NoResolveGuids_TenantIdKeepsLegacyText()
    {
        var markdown = RenderAzureRm("azurerm_key_vault", $$"""{"name":"kv","tenant_id":"{{TenantId}}"}""", "--no-resolve-guids");

        markdown.Should().NotContain("🆔\u00A0Identifiers");
        markdown.Should().NotContain("| Contoso |");
    }

    private static string RenderAzureRm(string type, string after, params string[] extraArgs)
        => Render(type, after, "registry.terraform.io/hashicorp/azurerm", extraArgs);

    private static string Render(string type, string after, string provider, params string[] extraArgs)
    {
        var mappingPath = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        File.WriteAllText(mappingPath, Mapping);
        try
        {
            var plan = PlanJson([Res(["create"], null, after, address: $"{type}.main", type: type, provider: provider)]);
            return RenderWithCliDefaults(plan, ["--hide-metadata", "--principal-mapping", mappingPath, .. extraArgs]).Markdown;
        }
        finally
        {
            File.Delete(mappingPath);
        }
    }
}
