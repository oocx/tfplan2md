using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests that the summary lines of existing resource types show resolved identities by name only, with the icon of
/// their kind, while the resource's legend lists every identifier, rendered through the real CLI composition.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (question 15, decided at UAT).
/// </summary>
public partial class SummaryLineLegendTests
{
    private const string SubscriptionId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string TenantId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";
    private const string UserId = "9b2c4d6e-8f01-4a23-b456-7890abcdef12";
    private const string GroupId = "4d5e6f70-8192-4a3b-8c5d-6e7f8091a2b3";
    private const string SpId = "5e6f7081-92a3-4b4c-9d6e-7f8091a2b3c4";
    private const string UnmappedId = "6f708192-a3b4-4c5d-8e7f-8091a2b3c4d5";
    private const string ReaderRoleId = "acdd72a7-3385-48ef-bd42-f606fba81ae7";
    private const string CustomRoleId = "11112222-3333-4444-8555-666677778888";
    private const string TwinUserId = "708192a3-b4c5-4d6e-8f90-91a2b3c4d5e6";
    private const string TwinGroupId = "8192a3b4-c5d6-4e7f-9a01-a2b3c4d5e6f7";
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
    private const string TenantRow = $"| Contoso | `{TenantId}` | mapping: tenants |";
    private const string ManagementGroupRow = "| Platform | `mg-platform` | mapping: managementGroups |";
    private const string UserReadAllRow = $"| User.Read.All | `{UserReadAllId}` | built-in |";

    private const string Mapping = $$"""
        {
          "users": { "{{UserId}}": "Jane Doe", "{{TwinUserId}}": "Twins" },
          "groups": { "{{GroupId}}": "Platform Team", "{{TwinGroupId}}": "Twins" },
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

    private const string GroupMemberServicePrincipal = $$"""
        "group_object_id":"{{GroupId}}","member_object_id":"{{SpId}}"
        """;

    private const string SameNameGroupMember = $$"""
        "group_object_id":"{{TwinGroupId}}","member_object_id":"{{TwinUserId}}"
        """;

    private const string GroupAppRoleAssignment = $$"""
        "app_role_id":"{{UserReadAllId}}","principal_object_id":"{{GroupId}}","resource_object_id":"{{SpId}}"
        """;

    private const string SameNameAppRoleAssignment = $$"""
        "app_role_id":"{{UserReadAllId}}","principal_object_id":"{{TwinGroupId}}","resource_object_id":"{{TwinUserId}}"
        """;

    private const string AppRoleAssignment = $$"""
        "app_role_id":"{{UserReadAllId}}","principal_object_id":"{{SpId}}","resource_object_id":"{{UnmappedId}}","resource_display_name":"Microsoft Graph"
        """;

    private const string DirectoryRoleAssignment = $$"""
        "role_definition_id":"{{UnmappedId}}","principal_object_id":"{{UserId}}"
        """;

    private const string DirectoryRoleAssignmentServicePrincipal = $$"""
        "role_definition_id":"{{UnmappedId}}","principal_object_id":"{{SpId}}"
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

    private const string TenantRootRolePolicy = $$"""
        "scope":"/providers/Microsoft.Management/managementGroups/{{TenantId}}","role_definition_id":"{{RolePath}}{{ReaderRoleId}}"
        """;

    private const string PimAssignment = $$"""
        "scope":"/subscriptions/{{SubscriptionId}}","role_definition_id":"/subscriptions/{{SubscriptionId}}{{RolePath}}{{ReaderRoleId}}","principal_id":"{{GroupId}}"
        """;

    /// <summary>
    /// An update that leaves the identity attributes alone shows them only on the summary line, so only the summary
    /// line can bring them into the legend. The line shows the name alone; the ID is in the legend.
    /// </summary>
    [Test]
    [Arguments("azuread_group_member", AzureAd, GroupMember, "👥_Platform Team → 👤_Jane Doe", new[] { GroupRow, UserRow })]
    [Arguments("azuread_group_member", AzureAd, GroupMemberServicePrincipal, "👥_Platform Team → 💻_Deploy App", new[] { GroupRow, SpRow })]
    [Arguments("azuread_app_role_assignment", AzureAd, AppRoleAssignment, $"💻_Deploy App → 🛡️_User.Read.All → 🎯_Microsoft Graph ({UnmappedId})", new[] { SpRow, UserReadAllRow })]
    [Arguments("azuread_app_role_assignment", AzureAd, GroupAppRoleAssignment, "👥_Platform Team → 🛡️_User.Read.All → 🎯_Deploy App", new[] { GroupRow, UserReadAllRow, SpRow })]
    [Arguments("azuread_directory_role_assignment", AzureAd, DirectoryRoleAssignment, $"👤_Jane Doe → 🛡️_{UnmappedId}", new[] { UserRow })]
    [Arguments("azuread_directory_role_assignment", AzureAd, DirectoryRoleAssignmentServicePrincipal, $"💻_Deploy App → 🛡️_{UnmappedId}", new[] { SpRow })]
    [Arguments("azuread_service_principal_delegated_permission_grant", AzureAd, PermissionGrant, $"💻_Deploy App → 📋_User.Read → 🎯_{UnmappedId}", new[] { SpRow })]
    [Arguments("azurerm_role_assignment", AzureRm, RoleAssignment, "👤_Jane Doe → 🛡️_Reader on subscription 🔑_Production", new[] { UserRow, ReaderRow, SubscriptionRow })]
    [Arguments("azurerm_role_assignment", AzureRm, ManagementGroupRoleAssignment, "👥_Platform Team → 🛡️_Custom Deployer on management group 🗂️_Platform", new[] { GroupRow, CustomRoleRow, ManagementGroupRow })]
    [Arguments("azurerm_role_assignment", AzureRm, TenantRootRoleAssignment, "💻_Deploy App → 🛡️_Reader on management group 🗂️_Tenant Contoso root", new[] { SpRow, ReaderRow, TenantRow })]
    [Arguments("azurerm_role_management_policy", AzureRm, RolePolicy, "🛡️_Reader in 📁_rg-app in subscription 🔑_Production", new[] { ReaderRow, SubscriptionRow })]
    [Arguments("azurerm_role_management_policy", AzureRm, ManagementGroupRolePolicy, "🛡️_Custom_Deployer in 🗂️_Platform", new[] { CustomRoleRow, ManagementGroupRow })]
    [Arguments("azurerm_role_management_policy", AzureRm, TenantRootRolePolicy, "🛡️_Reader in 🗂️_Tenant Contoso root", new[] { ReaderRow, TenantRow })]
    [Arguments("azurerm_pim_eligible_role_assignment", AzureRm, PimAssignment, "Assign 🛡️_Reader to 👥_Platform Team", new[] { ReaderRow, GroupRow })]
    public void Render_IdentityOnlyOnSummaryLine_NameOnLineAndIdInLegend(string type, string provider, string attributes, string expectedText, string[] expectedRows)
    {
        var before = $$"""{ {{attributes}},"note":"old" }""";
        var after = $$"""{ {{attributes}},"note":"new" }""";

        var markdown = Render(type, provider, ["update"], before, after);
        var legacy = Render(type, provider, ["update"], before, after, "--no-resolve-guids");

        SummaryText(markdown, type).Should().Be(expectedText);
        LegendRows(markdown).Should().Equal(expectedRows);
        markdown.Should().Contain($"🆔\u00A0Identifiers ({expectedRows.Length})");
        legacy.Should().NotContain("🆔\u00A0Identifiers");
    }

    /// <summary>
    /// With <c>--no-resolve-guids</c> the summary line keeps the ID and the icon it had before this feature.
    /// </summary>
    [Test]
    [Arguments("azuread_group_member", AzureAd, GroupMember, $"👥_Platform Team ({GroupId}) → 👤_Jane Doe ({UserId})")]
    [Arguments("azuread_app_role_assignment", AzureAd, AppRoleAssignment, $"👤_Deploy App ({SpId}) → 🛡️_User.Read.All → 🎯_Microsoft Graph ({UnmappedId})")]
    [Arguments("azurerm_role_management_policy", AzureRm, TenantRootRolePolicy, $"🛡️_Reader in 🗂️_Tenant Contoso ({TenantId}) root")]
    [Arguments("azurerm_role_management_policy", AzureRm, RolePolicy, $"🛡️_Reader in 📁_rg-app in subscription 🔑_Production ({SubscriptionId})")]
    public void Render_NoResolveGuids_SummaryLineKeepsIdAndIcon(string type, string provider, string attributes, string expectedText)
        => SummaryText(Render(type, provider, ["create"], null, $$"""{ {{attributes}} }""", "--no-resolve-guids"), type).Should().Be(expectedText);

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
        var markdown = Render(type, provider, ["create"], null, $$"""{ {{attributes}} }""");

        var ids = LegendRows(markdown).Select(row => row.Split('|')[2].Trim(' ', '`')).ToList();
        ids.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        SummaryText(markdown, type).Should().NotContainAny(ids, "an ID in the legend is not repeated on the summary line");
    }

    /// <summary>
    /// Two objects that share a name in one resource show their IDs, on the summary line as in the table.
    /// </summary>
    [Test]
    [Arguments("azuread_group_member", AzureAd, SameNameGroupMember, $"👥_Twins ({TwinGroupId}) → 👤_Twins ({TwinUserId})")]
    [Arguments("azuread_app_role_assignment", AzureAd, SameNameAppRoleAssignment, $"👥_Twins ({TwinGroupId}) → 🛡️_User.Read.All → 🎯_Twins ({TwinUserId})")]
    public void Render_TwoIdentitiesWithSameName_SummaryLineShowsIds(string type, string provider, string attributes, string expectedText)
        => SummaryText(Render(type, provider, ["update"], $$"""{ {{attributes}},"note":"old" }""", $$"""{ {{attributes}},"note":"new" }"""), type).Should().Be(expectedText);

    /// <summary>
    /// A same-name object that only the table shows also adds the ID on the summary line.
    /// </summary>
    [Test]
    public void Render_MemberReplacedBySameName_SummaryLineAndTableShowIds()
    {
        var markdown = Render(
            "azurerm_role_assignment",
            AzureRm,
            ["update"],
            $$"""{ "scope":"/subscriptions/{{SubscriptionId}}","principal_id":"{{TwinGroupId}}","role_definition_name":"Reader" }""",
            $$"""{ "scope":"/subscriptions/{{SubscriptionId}}","principal_id":"{{TwinUserId}}","role_definition_name":"Reader" }""");

        SummaryText(markdown, "azurerm_role_assignment").Should().StartWith($"👤_Twins ({TwinUserId}) → ");
        markdown.Should().Contain($"| principal_id | `👥\u00A0Twins ({TwinGroupId})` | `👤\u00A0Twins ({TwinUserId})` |");
    }

    /// <summary>
    /// The mapped kind also wins over a different <c>principal_type</c>, because the table cell shows the mapped kind.
    /// </summary>
    [Test]
    public void Render_PimPrincipalTypeDiffersFromMappedKind_SummaryIconMatchesCell()
    {
        var markdown = Render("azurerm_pim_eligible_role_assignment", AzureRm, ["create"], null, $$"""{ {{PimAssignment}},"principal_type":"User" }""");

        SummaryText(markdown, "azurerm_pim_eligible_role_assignment").Should().EndWith("to 👥_Platform Team");
        markdown.Should().Contain("| principal_id | `👥\u00A0Platform Team` |");
    }

    /// <summary>
    /// A mapping without object types gives no kind, so the summary line keeps the icon of its attribute.
    /// </summary>
    [Test]
    public void Render_FlatMapping_SummaryLineKeepsAttributeIcon()
    {
        var after = $$"""{ {{AppRoleAssignment}} }""";
        var markdown = RenderWithMapping($$"""{ "{{SpId}}": "Deploy App" }""", "azuread_app_role_assignment", AzureAd, ["create"], null, after);

        SummaryText(markdown, "azuread_app_role_assignment").Should().StartWith("👤_Deploy App → ");
    }

    /// <summary>
    /// Names from the mapping file are untrusted: none of their characters may become markup on the summary line.
    /// </summary>
    [Test]
    [Arguments("azuread_group_member", AzureAd, GroupMember, GroupId, "groups")]
    [Arguments("azurerm_role_management_policy", AzureRm, RolePolicy, SubscriptionId, "subscriptions")]
    [Arguments("azurerm_role_management_policy", AzureRm, TenantRootRolePolicy, TenantId, "tenants")]
    public void Render_NameWithSpecialCharacters_SafeOnSummaryLine(string type, string provider, string attributes, string id, string section)
    {
        const string name = "R&D `x` <b> | y";
        var entries = section == "groups" ? $$"""{ "{{id}}": "{{name}}" }""" : $$"""[ { "id": "{{id}}", "displayName": "{{name}}" } ]""";
        var mapping = $$"""{ "{{section}}": {{entries}} }""";

        var line = SummaryLine(RenderWithMapping(mapping, type, provider, ["create"], null, $$"""{ {{attributes}} }"""), type);

        line.Replace("&#96;", "`", StringComparison.Ordinal).Should().MatchRegex("<code>[^<]*R&amp;D `x` &lt;b&gt; &#124; y[^<]*</code>");
    }

    /// <summary>
    /// A name that comes from the resource's own attributes, or an ID without a name, is not a resolution: the legend has no
    /// row for it, so the ID stays on the line.
    /// </summary>
    [Test]
    public void Render_NameFromOwnAttributes_IdStaysOnSummaryLine()
    {
        var markdown = Render("azuread_app_role_assignment", AzureAd, ["update"], $$"""{ {{AppRoleAssignment}},"note":"old" }""", $$"""{ {{AppRoleAssignment}},"note":"new" }""");

        SummaryText(markdown, "azuread_app_role_assignment").Should().EndWith($"🎯_Microsoft Graph ({UnmappedId})");
        LegendRows(markdown).Should().NotContain(row => row.Contains(UnmappedId, StringComparison.Ordinal));
    }

    /// <summary>
    /// Returns the visible text after the resource name, with <c>_</c> for the non-breaking space after an icon.
    /// </summary>
    private static string SummaryText(string markdown, string type)
    {
        var line = SummaryLine(markdown, type);
        var detail = line[(line.IndexOf(" — ", StringComparison.Ordinal) + 3)..];
        return TagRegex().Replace(detail, string.Empty).Replace('\u00A0', '_');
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
        => RenderWithMapping(Mapping, type, provider, actions, before, after, extraArgs);

    private static string RenderWithMapping(string mapping, string type, string provider, string[] actions, string? before, string after, params string[] extraArgs)
    {
        var mappingPath = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        File.WriteAllText(mappingPath, mapping);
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
    [GeneratedRegex("<[^>]+>", RegexOptions.None, 1000)]
    private static partial Regex TagRegex();
}
