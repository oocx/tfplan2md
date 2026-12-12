using System;
using System.IO;
using System.Linq;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests that the summary lines of existing resource types keep their text while every identity they resolve is
/// listed in the resource's legend, rendered through the real CLI composition.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (open question 15).
/// </summary>
public class SummaryLineLegendTests
{
    private const string SubscriptionId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string TenantId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";
    private const string UserId = "9b2c4d6e-8f01-4a23-b456-7890abcdef12";
    private const string GroupId = "4d5e6f70-8192-4a3b-8c5d-6e7f8091a2b3";
    private const string SpId = "5e6f7081-92a3-4b4c-9d6e-7f8091a2b3c4";
    private const string UnmappedId = "6f708192-a3b4-4c5d-8e7f-8091a2b3c4d5";
    private const string ReaderRoleId = "acdd72a7-3385-48ef-bd42-f606fba81ae7";
    private const string CustomRoleId = "11112222-3333-4444-8555-666677778888";
    private const string UserReadAllId = "df021288-bdef-4463-88db-98f22de89214";
    private const string RolePath = "/providers/Microsoft.Authorization/roleDefinitions/";

    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string AzureAd = "registry.terraform.io/hashicorp/azuread";

    private const string UserRow = $"| Jane Doe | `{UserId}` | mapping: users |";
    private const string GroupRow = $"| Platform Team | `{GroupId}` | mapping: groups |";
    private const string SpRow = $"| Deploy App | `{SpId}` | mapping: servicePrincipals |";
    private const string ReaderRow = $"| Reader | `{ReaderRoleId}` | built-in |";
    private const string CustomRoleRow = $"| Custom Deployer | `{CustomRoleId}` | mapping: roles |";
    private const string SubscriptionRow = $"| Production | `{SubscriptionId}` | mapping: subscriptions |";

    private const string Mapping = $$"""
        {
          "users": { "{{UserId}}": "Jane Doe" },
          "groups": { "{{GroupId}}": "Platform Team" },
          "servicePrincipals": { "{{SpId}}": "Deploy App" },
          "tenants": [ { "id": "{{TenantId}}", "displayName": "Contoso" } ],
          "subscriptions": [ { "id": "{{SubscriptionId}}", "displayName": "Production" } ],
          "managementGroups": [ { "id": "mg-platform", "displayName": "Platform" } ],
          "roles": [ { "id": "{{CustomRoleId}}", "displayName": "Custom Deployer" } ]
        }
        """;

    private const string GroupMember = $$"""
        "group_object_id":"{{GroupId}}","member_object_id":"{{UserId}}"
        """;

    private const string AppRoleAssignment = $$"""
        "app_role_id":"{{UserReadAllId}}","principal_object_id":"{{SpId}}","resource_object_id":"{{UnmappedId}}","resource_display_name":"Microsoft Graph"
        """;

    private const string DirectoryRoleAssignment = $$"""
        "role_definition_id":"{{UnmappedId}}","principal_object_id":"{{UserId}}"
        """;

    private const string PermissionGrant = $$"""
        "service_principal_object_id":"{{SpId}}","resource_object_id":"{{UnmappedId}}","claim_values":["User.Read"]
        """;

    private const string RoleAssignment = $$"""
        "scope":"/subscriptions/{{SubscriptionId}}","role_definition_id":"/subscriptions/{{SubscriptionId}}{{RolePath}}{{ReaderRoleId}}","principal_id":"{{UserId}}","principal_type":"User"
        """;

    private const string ManagementGroupRoleAssignment = $$"""
        "scope":"/providers/Microsoft.Management/managementGroups/mg-platform","role_definition_id":"{{RolePath}}{{CustomRoleId}}","principal_id":"{{GroupId}}","principal_type":"Group"
        """;

    private const string TenantRootRoleAssignment = $$"""
        "scope":"/providers/Microsoft.Management/managementGroups/{{TenantId}}","role_definition_id":"{{RolePath}}{{ReaderRoleId}}","principal_id":"{{SpId}}","principal_type":"ServicePrincipal"
        """;

    private const string RolePolicy = $$"""
        "scope":"/subscriptions/{{SubscriptionId}}/resourceGroups/rg-app","role_definition_id":"/subscriptions/{{SubscriptionId}}{{RolePath}}{{ReaderRoleId}}"
        """;

    private const string ManagementGroupRolePolicy = $$"""
        "scope":"/providers/Microsoft.Management/managementGroups/mg-platform","role_definition_id":"{{RolePath}}{{CustomRoleId}}"
        """;

    private const string PimAssignment = $$"""
        "scope":"/subscriptions/{{SubscriptionId}}","role_definition_id":"/subscriptions/{{SubscriptionId}}{{RolePath}}{{ReaderRoleId}}","principal_id":"{{GroupId}}"
        """;

    /// <summary>
    /// An update that leaves the identity attributes alone shows them only on the summary line, so only the summary
    /// line can bring them into the legend.
    /// </summary>
    [Test]
    [Arguments("azuread_group_member", AzureAd, GroupMember, new[] { GroupRow, UserRow })]
    [Arguments("azuread_app_role_assignment", AzureAd, AppRoleAssignment, new[] { SpRow, $"| User.Read.All | `{UserReadAllId}` | built-in |" })]
    [Arguments("azuread_directory_role_assignment", AzureAd, DirectoryRoleAssignment, new[] { UserRow })]
    [Arguments("azuread_service_principal_delegated_permission_grant", AzureAd, PermissionGrant, new[] { SpRow })]
    [Arguments("azurerm_role_assignment", AzureRm, RoleAssignment, new[] { UserRow, ReaderRow, SubscriptionRow })]
    [Arguments("azurerm_role_assignment", AzureRm, ManagementGroupRoleAssignment, new[] { GroupRow, CustomRoleRow, "| Platform | `mg-platform` | mapping: managementGroups |" })]
    [Arguments("azurerm_role_assignment", AzureRm, TenantRootRoleAssignment, new[] { SpRow, ReaderRow, $"| Contoso | `{TenantId}` | mapping: tenants |" })]
    [Arguments("azurerm_role_management_policy", AzureRm, RolePolicy, new[] { ReaderRow, SubscriptionRow })]
    [Arguments("azurerm_role_management_policy", AzureRm, ManagementGroupRolePolicy, new[] { CustomRoleRow, "| Platform | `mg-platform` | mapping: managementGroups |" })]
    [Arguments("azurerm_pim_eligible_role_assignment", AzureRm, PimAssignment, new[] { ReaderRow, GroupRow })]
    public void Render_IdentityOnlyOnSummaryLine_ListedInLegendWithUnchangedSummary(string type, string provider, string attributes, string[] expectedRows)
    {
        var before = $$"""{ {{attributes}},"note":"old" }""";
        var after = $$"""{ {{attributes}},"note":"new" }""";

        var markdown = Render(type, provider, ["update"], before, after);
        var legacy = Render(type, provider, ["update"], before, after, "--no-resolve-guids");

        SummaryLine(markdown, type).Should().Be(SummaryLine(legacy, type), "a summary line keeps its text");
        LegendRows(markdown).Should().Equal(expectedRows);
        markdown.Should().Contain($"🆔\u00A0Identifiers ({expectedRows.Length})");
        legacy.Should().NotContain("🆔\u00A0Identifiers");
    }

    /// <summary>
    /// A created resource shows the same identities on the summary line and in its table; the legend lists each once.
    /// </summary>
    [Test]
    [Arguments("azuread_group_member", AzureAd, GroupMember)]
    [Arguments("azuread_app_role_assignment", AzureAd, AppRoleAssignment)]
    [Arguments("azuread_service_principal_delegated_permission_grant", AzureAd, PermissionGrant)]
    [Arguments("azurerm_role_assignment", AzureRm, RoleAssignment)]
    [Arguments("azurerm_role_assignment", AzureRm, ManagementGroupRoleAssignment)]
    [Arguments("azurerm_role_assignment", AzureRm, TenantRootRoleAssignment)]
    [Arguments("azurerm_role_management_policy", AzureRm, RolePolicy)]
    [Arguments("azurerm_pim_eligible_role_assignment", AzureRm, PimAssignment)]
    public void Render_IdentityOnSummaryLineAndInTable_ListedOnce(string type, string provider, string attributes)
    {
        var after = $$"""{ {{attributes}} }""";

        var markdown = Render(type, provider, ["create"], null, after);
        var legacy = Render(type, provider, ["create"], null, after, "--no-resolve-guids");

        SummaryLine(markdown, type).Should().Be(SummaryLine(legacy, type), "a summary line keeps its text");
        LegendRows(markdown).Select(row => row.Split('|')[2].Trim()).Should().NotBeEmpty().And.OnlyHaveUniqueItems();
    }

    /// <summary>
    /// A name that comes from the resource's own attributes, or an ID without a name, is not a resolution.
    /// </summary>
    [Test]
    public void Render_SummaryValueWithoutMapping_NoLegendRow()
    {
        var markdown = Render("azuread_app_role_assignment", AzureAd, ["update"], $$"""{ {{AppRoleAssignment}},"note":"old" }""", $$"""{ {{AppRoleAssignment}},"note":"new" }""");

        SummaryLine(markdown, "azuread_app_role_assignment").Should().Contain("Microsoft Graph").And.Contain(UnmappedId);
        LegendRows(markdown).Should().NotContain(row => row.Contains(UnmappedId, StringComparison.Ordinal));
    }

    private static string SummaryLine(string markdown, string type)
        => markdown.Split('\n').Single(line => line.StartsWith("<summary>", StringComparison.Ordinal) && line.Contains(type, StringComparison.Ordinal));

    private static string[] LegendRows(string markdown)
        => markdown.Split('\n')
            .SkipWhile(line => !line.Contains("🆔\u00A0Identifiers (", StringComparison.Ordinal))
            .TakeWhile(line => line != "</details>")
            .Where(line => line.StartsWith('|') && !line.StartsWith("| Name |", StringComparison.Ordinal) && !line.StartsWith("| ---", StringComparison.Ordinal))
            .ToArray();

    private static string Render(string type, string provider, string[] actions, string? before, string after, params string[] extraArgs)
    {
        var mappingPath = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        File.WriteAllText(mappingPath, Mapping);
        try
        {
            var plan = PlanJson([Res(actions, before, after, address: $"{type}.main", type: type, provider: provider)]);
            return RenderWithCliDefaults(plan, ["--hide-metadata", "--principal-mapping", mappingPath, .. extraArgs]).Markdown;
        }
        finally
        {
            File.Delete(mappingPath);
        }
    }
}
