using System;
using System.IO;
using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Render tests for generic identity resolution through the real CLI composition: name-only cells, the per-resource
/// legend, ambiguity, collisions, masking and the msgraph section order.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Task 8, test plan).
/// </summary>
public class IdentityResolutionRenderingTests
{
    private const string MsGraph = "registry.terraform.io/microsoft/msgraph";
    private const string AzureRm = "registry.terraform.io/hashicorp/azurerm";
    private const string AzApi = "registry.terraform.io/azure/azapi";
    private const string AzureAd = "registry.terraform.io/hashicorp/azuread";
    private const string JaneId = "44444444-4444-4444-8444-444444444444";
    private const string GroupId = "22222222-2222-4222-8222-222222222222";
    private const string UnmappedId = "aaaaaaaa-0000-4000-8000-00000000c0de";

    private static readonly string SamplePrincipals = Path.Combine("TestData", "identity-resolution-principals.json");

    [Test]
    public void Render_MsGraphResourceBodyGuid_ShowsNameOnly()
    {
        var markdown = RenderSample();
        var block = ResourceBlock(markdown, "require_phish_resistant_admins");

        block.Should().Contain("| body.conditions.users.excludeGroups | `👥\u00A0CA Exclusion - Emergency` |");
        block.Should().Contain($"| CA Exclusion - Emergency | `{GroupId}` | mapping: groups |");
    }

    [Test]
    public void Render_MsGraphUpdateResourceBodyGuid_ShowsNameOnly()
    {
        var block = ResourceBlock(RenderSample(), "cross_tenant_partner");

        block.Should().Contain("| `AllUsers` | `👥\u00A0CA Exclusion - Service Accounts` |");
        block.Should().Contain("| CA Exclusion - Service Accounts | `23232323-2323-4323-8323-232323232323` | mapping: groups |");
    }

    [Test]
    public void Render_CompactCollectionElements_NameOnly()
    {
        var block = ResourceBlock(RenderSample(), "require_phish_resistant_admins");

        block.Should().Contain("`🛡️\u00A0Global Administrator`<br>`🛡️\u00A0Security Administrator`<br>");
        block.Should().Contain("| Global Administrator | `62e90394-69f5-4237-9190-012177145e10` | built-in |");
    }

    [Test]
    public void Render_UnresolvedRandomGuid_ShownInFull()
    {
        var block = ResourceBlock(RenderSample(), "require_phish_resistant_admins");

        block.Should().Contain($"<br>`{UnmappedId}` |");
        block.Should().NotContain($"| `{UnmappedId}` |", "an unresolved value adds no legend row");
    }

    [Test]
    public void Render_ResolvedInTableCell_NameOnly()
    {
        var block = ResourceBlock(RenderSample(), "require_phish_resistant_admins");

        block.Should().Contain("| body.conditions.users.excludeUsers | `👤\u00A0Break Glass Account` |");
        block.Should().NotContain("Break Glass Account (11111111");
    }

    [Test]
    public void Render_SampleCaPolicy_LegendCountMatchesRows()
    {
        var block = ResourceBlock(RenderSample(), "require_compliant_admin_portals");

        block.Should().Contain("<details><summary>🆔\u00A0Identifiers (8)</summary>");
        block.Should().Contain("| Any location | `All` | built-in keyword |");
    }

    [Test]
    public void Render_MsGraphWithLargeValues_OrderTableLargeValuesLegendProviderSettings()
    {
        var body = $$"""{"displayName":"Policy","description":"line one\nline two","conditions":{"users":{"excludeUsers":["{{JaneId}}"]} } }""";
        var after = $$"""{"url":"identity/conditionalAccess/policies","api_version":"v1.0","body":{{body}}}""";
        var markdown = RenderWith(SamplePrincipals, [Res(["create"], null, after, address: "msgraph_resource.policy", type: "msgraph_resource", provider: MsGraph)]);

        var table = markdown.IndexOf("| body.conditions.users.excludeUsers | `👤\u00A0Jane Doe` |", StringComparison.Ordinal);
        var large = markdown.IndexOf("Large values", StringComparison.Ordinal);
        var legend = markdown.IndexOf("🆔\u00A0Identifiers (1)", StringComparison.Ordinal);
        var settings = markdown.IndexOf("<summary>Provider settings</summary>", StringComparison.Ordinal);
        table.Should().BeGreaterThan(-1);
        large.Should().BeGreaterThan(table);
        legend.Should().BeGreaterThan(large);
        settings.Should().BeGreaterThan(legend);
    }

    [Test]
    public void Render_AzApiBodyGuid_ShowsNameOnly()
    {
        var after = $$"""{"type":"Microsoft.Authorization/roleAssignments@2022-04-01","name":"ra","body":{"properties":{"assignedTo":"{{JaneId}}"} } }""";
        var markdown = RenderWith(SamplePrincipals, [Res(["create"], null, after, address: "azapi_resource.ra", type: "azapi_resource", provider: AzApi)]);

        markdown.Should().Contain("`👤\u00A0Jane Doe`");
        markdown.Should().Contain($"| Jane Doe | `{JaneId}` | mapping: users |");
    }

    [Test]
    public void Render_AzurermArbitraryAttributeGuid_ShowsNameOnly()
    {
        var after = $$"""{"name":"x","owner_reference":"{{JaneId}}"}""";
        var markdown = RenderWith(SamplePrincipals, [Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm)]);

        markdown.Should().Contain("| owner_reference | `👤\u00A0Jane Doe` |");
        markdown.Should().Contain($"| Jane Doe | `{JaneId}` | mapping: users |");
    }

    [Test]
    public void Render_GuidOfPlanGroup_ShowsGroupNameWithPlanSource()
    {
        const string planGroupId = "5a5a5a5a-5a5a-4a5a-8a5a-5a5a5a5a5a5a";
        var group = Res(["no-op"], $$"""{"display_name":"Platform Admins","object_id":"{{planGroupId}}"}""", $$"""{"display_name":"Platform Admins","object_id":"{{planGroupId}}"}""", address: "azuread_group.admins", type: "azuread_group", provider: AzureAd);
        var user = Res(["create"], null, $$"""{"name":"x","admin_group":"{{planGroupId}}"}""", address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm);

        var markdown = RenderWith(null, [group, user]);

        markdown.Should().Contain("| admin_group | `👥\u00A0Platform Admins` |");
        markdown.Should().Contain($"| Platform Admins | `{planGroupId}` | plan: azuread_group.admins |");
    }

    [Test]
    public void Render_AmbiguousGuid_RawCellAndTwoAmbiguousLegendRows()
    {
        const string sharedId = "6b6b6b6b-6b6b-4b6b-8b6b-6b6b6b6b6b6b";
        var mapping = $$"""{"users":{"{{sharedId}}":"Alex"},"servicePrincipals":{"{{sharedId}}":"Deploy App"} }""";
        var after = $$"""{"name":"x","owner_reference":"{{sharedId}}"}""";

        var markdown = RenderWithMappingJson(mapping, [Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm)]);

        markdown.Should().Contain($"| owner_reference | `{sharedId}` |");
        markdown.Should().Contain($"| Alex | `{sharedId}` | mapping: users (ambiguous) |");
        markdown.Should().Contain($"| Deploy App | `{sharedId}` | mapping: servicePrincipals (ambiguous) |");
    }

    [Test]
    public void Render_RemovedAndAddedJohnSmith_IdsInlineAndTwoLegendRows()
    {
        const string first = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        const string second = "8d8d8d8d-8d8d-4d8d-8d8d-8d8d8d8d8d8d";
        var mapping = $$"""{"users":{"{{first}}":"John Smith","{{second}}":"John Smith"} }""";
        var before = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{first}}"]} } } }""";
        var after = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{second}}"]} } } }""";

        var markdown = RenderWithMappingJson(mapping, [Res(["update"], before, after, address: "msgraph_resource.p", type: "msgraph_resource", provider: MsGraph)]);

        markdown.Should().Contain($"👤\u00A0John Smith ({first})");
        markdown.Should().Contain($"👤\u00A0John Smith ({second})");
        markdown.Should().Contain($"| John Smith | `{first}` | mapping: users |");
        markdown.Should().Contain($"| John Smith | `{second}` | mapping: users |");
    }

    [Test]
    public void Render_CollectionSwapsTwoSameNameGuids_OneRemovedOneAdded()
    {
        const string first = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        const string second = "8d8d8d8d-8d8d-4d8d-8d8d-8d8d8d8d8d8d";
        const string kept = "9e9e9e9e-9e9e-4e9e-8e9e-9e9e9e9e9e9e";
        var mapping = $$"""{"users":{"{{first}}":"John Smith","{{second}}":"John Smith","{{kept}}":"Kim Lee"} }""";
        var before = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{kept}}","{{first}}"]} } } }""";
        var after = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{kept}}","{{second}}"]} } } }""";

        var markdown = RenderWithMappingJson(mapping, [Res(["update"], before, after, address: "msgraph_resource.p", type: "msgraph_resource", provider: MsGraph)]);

        var row = markdown.Split('\n').Single(l => l.StartsWith("| body.conditions.users.excludeUsers", StringComparison.Ordinal));
        row.Split('➖').Length.Should().Be(2, "one element is removed");
        row.Split('➕').Length.Should().Be(2, "one element is added");
        row.Should().Contain($"➖\u00A0`👤\u00A0John Smith ({first})`");
        row.Should().Contain($"➕\u00A0`👤\u00A0John Smith ({second})`");
    }

    [Test]
    public void Render_MaskedMappedGuid_PlaceholderNoLegendRow()
    {
        var after = $$"""{"name":"x","owner_reference":"{{JaneId}}"}""";
        var resource = Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm, afterSensitive: """{"owner_reference":true}""");

        var markdown = RenderWith(SamplePrincipals, [resource]);

        markdown.Should().Contain("| owner_reference | `(sensitive)` |");
        markdown.Should().NotContain("Jane Doe");
        markdown.Should().NotContain("🆔\u00A0Identifiers");
    }

    [Test]
    public void Render_ShowSensitiveMappedGuid_Resolves()
    {
        var after = $$"""{"name":"x","owner_reference":"{{JaneId}}"}""";
        var resource = Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm, afterSensitive: """{"owner_reference":true}""");

        var markdown = RenderWith(SamplePrincipals, [resource], "--show-sensitive");

        markdown.Should().Contain("| owner_reference | `👤\u00A0Jane Doe` |");
    }

    [Test]
    public void Render_AzureAdConditionalAccessPolicy_IncludedUsersAllAndAuthStrengthResolved()
    {
        var after = """
            {"display_name":"Admins MFA","state":"enabled",
             "conditions":[{"client_app_types":["all"],"users":[{"included_users":["All"]}]}],
             "grant_controls":[{"operator":"OR","authentication_strength_policy_id":"00000000-0000-0000-0000-000000000004"}]}
            """;
        var markdown = RenderWith(null, [Res(["create"], null, after, address: "azuread_conditional_access_policy.p", type: "azuread_conditional_access_policy", provider: AzureAd)]);

        markdown.Should().Contain("All users");
        markdown.Should().Contain("| All users | `All` | built-in keyword |");
        markdown.Should().Contain("Phishing-resistant MFA");
        markdown.Should().Contain("| Phishing-resistant MFA | `00000000-0000-0000-0000-000000000004` | built-in (path hint) |");
    }

    [Test]
    public void Render_NameWithPipeBacktickAngleAmpersand_SafeInCellAndLegend()
    {
        var mapping = $$"""{"users":{"{{JaneId}}":"A|B <x> & `y`"} }""";
        var after = $$"""{"name":"x","owner_reference":"{{JaneId}}"}""";

        var markdown = RenderWithMappingJson(mapping, [Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm)]);

        markdown.Should().Contain("| owner_reference | <code>👤\u00A0A&#124;B &lt;x&gt; &amp; &#96;y&#96;</code> |", "a backtick would end a markdown code span and leave <x> as HTML");
        markdown.Should().Contain($"| A&#124;B &lt;x&gt; &amp; \\`y\\` | `{JaneId}` | mapping: users |", "the legend name cell escapes HTML and the pipe");
    }

    /// <summary>
    /// Verifies that a name cannot end its code formatting and add markdown or HTML, and that ordinary names keep the
    /// markdown code span.
    /// </summary>
    [Test]
    public void FormatNameCodeTable_SpecialCharacters_EncodedOnlyWhenCodeSpanWouldBreak()
    {
        MarkdownHelpers.FormatNameCodeTable("👤 Jane <x> | Doe").Should().Be("`👤 Jane <x> \\| Doe`");
        MarkdownHelpers.FormatNameCodeTable("R&D").Should().Be("<code>R&amp;D</code>");
        MarkdownHelpers.FormatNameCodeTable("a`</details>*b*_[c]\\~").Should().Be("<code>a&#96;&lt;/details&gt;&#42;b&#42;&#95;&#91;c&#93;&#92;&#126;</code>");
    }

    [Test]
    public void Render_NoResolveGuids_ArbitraryAttributeRaw()
    {
        var after = $$"""{"name":"x","owner_reference":"{{JaneId}}"}""";
        var markdown = RenderWith(SamplePrincipals, [Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: AzureRm)], "--no-resolve-guids");

        markdown.Should().Contain($"| owner_reference | `{JaneId}` |");
        markdown.Should().NotContain("🆔\u00A0Identifiers");
    }

    private static string RenderSample()
        => RenderWithCliDefaults(
            File.ReadAllText(Path.Combine("TestData", "identity-resolution-plan.json")),
            "--hide-metadata",
            "--principal-mapping",
            SamplePrincipals).Markdown;

    private static string RenderWith(string? mappingPath, Resource[] resources, params string[] extraArgs)
    {
        string[] mappingArgs = mappingPath is null ? [] : ["--principal-mapping", mappingPath];
        return RenderWithCliDefaults(PlanJson(resources), ["--hide-metadata", .. mappingArgs, .. extraArgs]).Markdown;
    }

    private static string RenderWithMappingJson(string mappingJson, Resource[] resources)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tfplan2md-147-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, mappingJson);
        try
        {
            return RenderWith(path, resources);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string ResourceBlock(string markdown, string marker)
    {
        var summary = markdown.IndexOf(marker, StringComparison.Ordinal);
        summary.Should().BeGreaterThan(-1, $"the report contains {marker}");
        var start = markdown.LastIndexOf("<details style=", summary, StringComparison.Ordinal);
        var next = markdown.IndexOf("<details style=", summary, StringComparison.Ordinal);
        return next < 0 ? markdown[start..] : markdown[start..next];
    }
}
