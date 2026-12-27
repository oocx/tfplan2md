using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests that the summary line of an existing resource type names an ID exactly when its table cell names it, with the
/// same name, and otherwise shows the raw ID, rendered through the real CLI composition.
/// Related feature: docs/features/147-guid-display-name-resolution/specification.md (Summary lines of existing resource types).
/// </summary>
public partial class SummaryLineCellAgreementTests
{
    private const string GlobalAdminId = "62e90394-69f5-4237-9190-012177145e10";
    private const string PlanGroupId = "1b2c3d4e-5f60-4718-8293-a4b5c6d7e8f9";
    private const string PlanUserId = "2c3d4e5f-6071-4829-93a4-b5c6d7e8f901";
    private const string PlanSpId = "3d4e5f60-7182-493a-a4b5-c6d7e8f90112";
    private const string PlanSpClientId = "4e5f6071-8293-4a4b-b5c6-d7e8f9011223";
    private const string PlanAppClientId = "5f607182-93a4-4b5c-86d7-e8f901122334";
    private const string SubscriptionId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string TenantId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";
    private const string AmbiguousId = "60718293-a4b5-4c6d-97e8-f90112233445";
    private const string UnknownId = "718293a4-b5c6-4d7e-a8f9-011223344556";
    private const string ReaderRoleId = "acdd72a7-3385-48ef-bd42-f606fba81ae7";
    private const string RolePath = "/providers/Microsoft.Authorization/roleDefinitions/";

    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string AzureAd = "registry.terraform.io/hashicorp/azuread";

    private const string GlobalAdminRow = $"| Global Administrator | `{GlobalAdminId}` | built-in |";
    private const string GroupRow = $"| Plan Team | `{PlanGroupId}` | plan: azuread_group.team |";
    private const string UserRow = $"| Plan User | `{PlanUserId}` | plan: azuread_user.someone |";
    private const string SpRow = $"| Plan App | `{PlanSpId}` | plan: azuread_service_principal.app |";
    private const string SubscriptionRow = $"| Production | `{SubscriptionId}` | mapping: subscriptions |";

    private const string Mapping = $$"""
        {
          "users": { "{{AmbiguousId}}": "Ambiguous User" },
          "servicePrincipals": { "{{AmbiguousId}}": "Ambiguous App" },
          "tenants": [ { "id": "{{TenantId}}", "displayName": "Contoso" } ],
          "subscriptions": [ { "id": "{{SubscriptionId}}", "displayName": "Production" } ]
        }
        """;

    private const string DirectoryRole = $$"""
        "role_definition_id":"{{GlobalAdminId}}","principal_object_id":"{{PlanUserId}}"
        """;

    private const string GroupMember = $$"""
        "group_object_id":"{{PlanGroupId}}","member_object_id":"{{PlanUserId}}"
        """;

    private const string AppRole = $$"""
        "app_role_id":"{{UnknownId}}","principal_object_id":"{{PlanGroupId}}","resource_object_id":"{{PlanSpId}}","resource_display_name":"Own Name"
        """;

    private const string PermissionGrant = $$"""
        "service_principal_object_id":"{{PlanSpId}}","resource_object_id":"{{UnknownId}}","claim_values":["User.Read"]
        """;

    private const string Pim = $$"""
        "scope":"/subscriptions/{{SubscriptionId}}","role_definition_id":"{{RolePath}}{{ReaderRoleId}}","principal_id":"{{PlanGroupId}}"
        """;

    private const string Consumption = $$"""
        "name":"budget","subscription_id":"{{SubscriptionId}}"
        """;

    /// <summary>
    /// The line shows icon and name of every ID its cell names, and the legend lists the ID, also when an update leaves
    /// the attribute alone and no cell is shown.
    /// </summary>
    [Test]
    [Arguments("azuread_directory_role_assignment", AzureAd, DirectoryRole, "👤_Plan User → 🛡️_Global Administrator", new[] { UserRow, GlobalAdminRow })]
    [Arguments("azuread_group_member", AzureAd, GroupMember, "👥_Plan Team → 👤_Plan User", new[] { GroupRow, UserRow })]
    [Arguments("azuread_app_role_assignment", AzureAd, AppRole, $"👥_Plan Team → 🛡️_{UnknownId} → 🎯_Plan App", new[] { GroupRow, SpRow })]
    [Arguments("azuread_service_principal_delegated_permission_grant", AzureAd, PermissionGrant, $"💻_Plan App → 📋_User.Read → 🎯_{UnknownId}", new[] { SpRow })]
    [Arguments("azurerm_consumption_budget_subscription", AzureRm, Consumption, "🆔_budget 🔑_Production | 1_🔧_note", new[] { SubscriptionRow })]
    public void Render_IdNamedByCell_SameNameOnSummaryLine(string type, string provider, string attributes, string expectedText, string[] expectedRows)
    {
        var updated = Render(type, provider, ["update"], $$"""{ {{attributes}},"note":"old" }""", $$"""{ {{attributes}},"note":"new" }""");
        var created = Render(type, provider, ["create"], null, $$"""{ {{attributes}} }""");

        SummaryText(updated, type).Should().Be(expectedText);
        LegendRows(updated, type).Should().Equal(expectedRows);
        LegendRows(created, type).Should().Equal(expectedRows);
        foreach (var row in expectedRows)
        {
            var name = row.Split('|')[1].Trim();
            Block(created, type).Should().MatchRegex($"\\| `[^`|]+ {Regex.Escape(name)}` \\|", "the cell shows the name");
        }
    }

    /// <summary>
    /// With <c>--no-resolve-guids</c> the same lines keep the raw IDs.
    /// </summary>
    [Test]
    [Arguments("azuread_directory_role_assignment", AzureAd, DirectoryRole, $"👤_{PlanUserId} → 🛡️_{GlobalAdminId}")]
    [Arguments("azuread_group_member", AzureAd, GroupMember, $"{PlanGroupId} → {PlanUserId}")]
    [Arguments("azuread_app_role_assignment", AzureAd, AppRole, $"👤_{PlanGroupId} → 🛡️_{UnknownId} → 🎯_Own Name ({PlanSpId})")]
    [Arguments("azurerm_pim_eligible_role_assignment", AzureRm, Pim, $"Assign 🛡️_Reader to {PlanGroupId}")]
    [Arguments("azurerm_consumption_budget_subscription", AzureRm, Consumption, $"🆔_budget 🔑_{SubscriptionId}")]
    public void Render_NoResolveGuids_SummaryLineKeepsRawIds(string type, string provider, string attributes, string expectedText)
        => SummaryText(Render(type, provider, ["create"], null, $$"""{ {{attributes}} }""", "--no-resolve-guids"), type).Should().Be(expectedText);

    [Test]
    public void Render_PimPrincipalKnownOnlyFromPlan_NamedOnSummaryLine()
    {
        var markdown = Render("azurerm_pim_eligible_role_assignment", AzureRm, ["create"], null, $$"""{ {{Pim}} }""");

        SummaryText(markdown, "azurerm_pim_eligible_role_assignment").Should().Be("Assign 🛡️_Reader to 👥_Plan Team");
        Block(markdown, "azurerm_pim_eligible_role_assignment").Should().Contain("| principal_id | `👥 Plan Team` |");
    }

    /// <summary>
    /// An ambiguous ID stays raw on the line, as in its cell, and the legend lists the candidates.
    /// </summary>
    [Test]
    [Arguments("create")]
    [Arguments("update")]
    public void Render_AmbiguousId_RawOnSummaryLineWithCandidatesInLegend(string action)
    {
        const string attributes = $$"""
            "group_object_id":"{{PlanGroupId}}","member_object_id":"{{AmbiguousId}}"
            """;
        var before = action == "create" ? null : $$"""{ {{attributes}},"note":"old" }""";

        var markdown = Render("azuread_group_member", AzureAd, [action], before, $$"""{ {{attributes}},"note":"new" }""");

        SummaryText(markdown, "azuread_group_member").Should().Be($"👥_Plan Team → {AmbiguousId}");
        LegendRows(markdown, "azuread_group_member").Should().Equal(
            GroupRow,
            $"| Ambiguous User | `{AmbiguousId}` | mapping: users (ambiguous) |",
            $"| Ambiguous App | `{AmbiguousId}` | mapping: servicePrincipals (ambiguous) |");
    }

    /// <summary>
    /// A resource is never named by itself: its own object ID stays raw on the line, as in the cell.
    /// </summary>
    [Test]
    public void Render_OwnIdAsSummaryName_StaysRaw()
    {
        var markdown = Render(
            "azuread_application",
            AzureAd,
            ["update"],
            $$"""{ "display_name":"Own App","object_id":"{{UnknownId}}","note":"old" }""",
            $$"""{ "display_name":"Own App","object_id":"{{UnknownId}}","note":"new" }""",
            "--summary-name-attributes",
            "object_id");

        SummaryText(markdown, "azuread_application").Should().Contain(UnknownId).And.NotContain("Own App");
        LegendRows(markdown, "azuread_application").Should().BeEmpty();
    }

    /// <summary>
    /// A configured summary name attribute that holds another object's ID is named like its cell.
    /// </summary>
    [Test]
    public void Render_ConfiguredSummaryNameAttributeWithId_NamedLikeCell()
    {
        var markdown = Render("example_access", "registry.terraform.io/example/example", ["create"], null, $$"""{ "owner_id":"{{PlanGroupId}}" }""", "--summary-name-attributes", "owner_id,display_name");

        SummaryText(markdown, "example_access").Should().Be("👥_Plan Team");
        Block(markdown, "example_access").Should().Contain("| owner_id | `👥 Plan Team` |");
    }

    [Test]
    [Arguments("azuread_group_member", AzureAd, GroupMember, "member_object_id", "Plan User")]
    [Arguments("azuread_directory_role_assignment", AzureAd, DirectoryRole, "role_definition_id", "Global Administrator")]
    [Arguments("azurerm_consumption_budget_subscription", AzureRm, Consumption, "subscription_id", "Production")]
    public void Render_SensitiveId_NeitherIdNorNameShown(string type, string provider, string attributes, string sensitiveAttribute, string name)
    {
        var resource = Res(["create"], null, $$"""{ {{attributes}} }""", address: $"{type}.main", type: type, afterSensitive: $$"""{ "{{sensitiveAttribute}}": true }""", provider: provider);

        var block = Block(Render(resource), type);

        block.Should().NotContain(name);
        LegendRows(block, type).Should().NotContain(row => row.Contains(name, StringComparison.Ordinal));
    }

    /// <summary>
    /// A service principal's <c>application_id</c> is named by the application it belongs to; when the only name is the one
    /// the line already shows, the ID stays.
    /// </summary>
    [Test]
    [Arguments(PlanAppClientId, "💻_Main SP (💻_Plan Registration)")]
    [Arguments(UnknownId, $"💻_Main SP (🆔_{UnknownId})")]
    public void Render_ServicePrincipalApplicationId_NamedUnlessOwnName(string applicationId, string expectedText)
    {
        var after = $$"""{ "display_name":"Main SP","application_id":"{{applicationId}}","client_id":"{{UnknownId}}" }""";

        SummaryText(Render("azuread_service_principal", AzureAd, ["update"], after, after.Replace("\"Main SP\"", "\"Main SP\",\"note\":\"new\"", StringComparison.Ordinal)), "azuread_service_principal").Should().Be(expectedText);
    }

    /// <summary>
    /// A tenant root management group shows the tenant name alone in tables; the ID is in the legend.
    /// </summary>
    [Test]
    [Arguments("azurerm_role_assignment", "`🗂️ Tenant Contoso root (Management Group)`")]
    [Arguments("azurerm_role_management_policy", "`🗂️ Tenant Contoso root`")]
    public void Render_TenantRootScope_CellShowsNameOnly(string type, string expectedCell)
    {
        const string attributes = $$"""
            { "scope":"/providers/Microsoft.Management/managementGroups/{{TenantId}}","role_definition_id":"{{RolePath}}{{ReaderRoleId}}" }
            """;

        var block = Block(Render(type, AzureRm, ["create"], null, attributes), type);
        var legacy = Render(type, AzureRm, ["create"], null, attributes, "--no-resolve-guids");

        block.Should().Contain(expectedCell).And.NotContain($"({TenantId})");
        LegendRows(block, type).Should().Contain($"| Contoso | `{TenantId}` | mapping: tenants |");
        legacy.Should().Contain($"Tenant Contoso ({TenantId}) root");
    }

    private static string SummaryText(string markdown, string type)
    {
        var line = Block(markdown, type).Split('\n')[0];
        var detail = line[(line.IndexOf(" — ", StringComparison.Ordinal) + 3)..];
        return TagRegex().Replace(detail, string.Empty).Replace(' ', '_');
    }

    /// <summary>
    /// Returns the markdown of the resource named <c>main</c> from its summary line to the next resource.
    /// </summary>
    private static string Block(string markdown, string type)
    {
        var start = Regex.Match(markdown, $"^<summary>[^\\n]*{type} <b><code>main</code></b>", RegexOptions.Multiline, TimeSpan.FromSeconds(1.5));
        start.Success.Should().BeTrue($"{type}.main is in the report");
        var next = markdown.IndexOf(" <b><code>", start.Index + start.Length, StringComparison.Ordinal);
        return next < 0 ? markdown[start.Index..] : markdown[start.Index..next];
    }

    private static string[] LegendRows(string markdown, string type)
        => Block(markdown, type).Split('\n')
            .SkipWhile(line => !line.Contains("🆔 Identifiers (", StringComparison.Ordinal))
            .TakeWhile(line => line != "</details>")
            .Where(line => line.StartsWith('|') && !line.StartsWith("| Name |", StringComparison.Ordinal) && !line.StartsWith("| ---", StringComparison.Ordinal))
            .ToArray();

    private static string Render(string type, string provider, string[] actions, string? before, string after, params string[] extraArgs)
        => Render(Res(actions, before, after, address: $"{type}.main", type: type, provider: provider), extraArgs);

    private static string Render(Resource resource, params string[] extraArgs)
    {
        var mappingPath = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        File.WriteAllText(mappingPath, Mapping);
        try
        {
            var plan = PlanJson(
            [
                resource,
                Named("azuread_group", "team", $$"""{ "object_id":"{{PlanGroupId}}","display_name":"Plan Team" }"""),
                Named("azuread_user", "someone", $$"""{ "object_id":"{{PlanUserId}}","display_name":"Plan User" }"""),
                Named("azuread_service_principal", "app", $$"""{ "object_id":"{{PlanSpId}}","client_id":"{{PlanSpClientId}}","display_name":"Plan App" }"""),
                Named("azuread_application", "registration", $$"""{ "client_id":"{{PlanAppClientId}}","display_name":"Plan Registration" }"""),
            ]);
            return RenderWithCliDefaults(plan, ["--hide-metadata", "--principal-mapping", mappingPath, .. extraArgs]).Markdown;
        }
        finally
        {
            File.Delete(mappingPath);
        }
    }

    private static Resource Named(string type, string name, string state)
        => Res(["no-op"], state, state, address: $"{type}.{name}", type: type, provider: AzureAd);

    [GeneratedRegex("<[^>]+>", RegexOptions.None, 1000)]
    private static partial Regex TagRegex();
}
