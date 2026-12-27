using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests that the HTML report formats values like the markdown report: semantic icons, readable Azure resource IDs,
/// resolved names with an identifier legend, and provider summary lines.
/// Related feature: docs/features/171-html-output/specification.md (§2.4, values and provider views).
/// </summary>
public partial class HtmlValueFormattingTests
{
    private static readonly Lazy<string> DemoHtml = new(() =>
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(DemoPaths.DemoPlanPath));
        return HtmlTestSupport.Render(plan, DemoPaths.DemoPrincipalsPath).Html;
    });

    [Test]
    public void ResolvedPrincipal_ShowsNameAndListsIdInLegend()
    {
        var resource = Article("module.security.azurerm_role_assignment.rg_reader");

        resource.Should().MatchRegex("<th scope=\"row\">principal_id</th><td><button type=\"button\" interestfor=\"(idp-[^\"]+)\" popovertarget=\"\\1\" popovertargetaction=\"show\" aria-label=\"👤\u00A0Jane Doe, show ID\"><code>👤\u00A0Jane Doe</code></button></td>");
        var popover = ChipPopoverRegex().Match(resource).Groups[1].Value;
        resource.Should().Contain($"<div class=\"value-popover\" popover id=\"{popover}\" role=\"group\" aria-label=\"ID of Jane Doe\"><p><strong>Jane Doe</strong></p><p>ID <code data-copy>00000000-0000-0000-0000-000000000001</code></p><p>Source: mapping: users</p></div>");
        resource.Should().Contain("<summary>🆔\u00A0Identifiers (3)</summary>");
        resource.Should().Contain("<tr><td>Jane Doe</td><td><code>00000000-0000-0000-0000-000000000001</code></td><td>mapping: users</td></tr>");
    }

    [Test]
    public void AzureScope_IsReadable()
        => Article("module.security.azurerm_role_assignment.rg_reader")
            .Should().MatchRegex("<td><code><span role=\"img\" aria-label=\"Resource group\" title=\"Resource group\">📁</span>\u00A0rg-tfplan2md-demo</code> <button type=\"button\" interestfor=\"(idp-[^\"]+)\" popovertarget=\"\\1\" popovertargetaction=\"show\" aria-label=\"Subscription Production, show ID\"><code><span role=\"img\" aria-label=\"Subscription\" title=\"Subscription\">🔑</span>\u00A0Production</code></button> <button type=\"button\" interestfor=\"(rid-[^\"]+)\" popovertarget=\"\\2\" popovertargetaction=\"show\" aria-label=\"Show full ID\">🔗</button></td>");

    [Test]
    public void RoleAssignment_SummaryLineShowsPrincipalRoleAndScope()
        => Article("module.security.azurerm_role_assignment.rg_reader")
            .Should().Contain("<span> — <code>👤\u00A0Jane Doe</code> → <code>🛡️\u00A0Reader</code> on <code>📁\u00A0rg-tfplan2md-demo</code></span>");

    [Test]
    public void SemanticIcons_AreShown()
    {
        var html = DemoHtml.Value;

        html.Should().Contain("<code>🌍\u00A0eastus</code>");
        html.Should().Contain("<code>🌐\u00A010.0.0.0/16</code>");
        html.Should().Contain("<code>✳️</code>");
    }

    [Test]
    public void SummaryLine_LeavesOutChangedAttributeNames()
    {
        // The markdown line names changed elements, which can sit in a block Terraform marks sensitive (R7).
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "azuredevops-variable-group-secret-value-plan.json")));
        var html = HtmlTestSupport.Render(plan, mappingPath: null).Html;

        // The variables table names the variable, as markdown does; the summary line does not.
        var summaries = string.Concat(html.Split("<summary", StringSplitOptions.None).Skip(1).Select(part => part[..part.IndexOf("</summary>", StringComparison.Ordinal)]));
        summaries.Should().NotContain("api_key");
        html.Should().Contain("<span> — <code>🆔\u00A0vg-updated</code></span>").And.NotContain("LEAK_");
    }

    [Test]
    public void SummaryLine_LeavesOutChangedAttributeNames_WhenChildCountsFollow()
    {
        // Merged child counts are appended after the changed attributes; the names must still be left out (R7).
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "azurerm-vnet-separate-subnets-plan.json")));
        var html = HtmlTestSupport.Render(plan, mappingPath: null).Html;

        html.Should().NotContain("🔧\u00A0address_space");
        html.Should().Contain("<code>🌐\u00A010.1.0.0/16</code> | ➕\u00A01 subnets | 🔄\u00A01 subnets | ❌\u00A01 subnets</span>");
    }

    [Test]
    public void SummaryLine_KeepsProviderTextBeforeTheDash()
    {
        // The API operation summary puts its display name between the resource name and the em dash.
        Article("azurerm_api_management_api_operation.get_profile").Should().Contain("<span> — <code>Get Profile</code> | ");
    }

    [Test]
    public void SameNameIds_ShowTheirIds_InACollection()
    {
        // Feature 147: two different IDs with the same name in one resource each show their ID after the name.
        const string first = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        const string second = "8d8d8d8d-8d8d-4d8d-8d8d-8d8d8d8d8d8d";
        const string kept = "9e9e9e9e-9e9e-4e9e-8e9e-9e9e9e9e9e9e";
        var mapping = $$"""{"users":{"{{first}}":"John Smith","{{second}}":"John Smith","{{kept}}":"Kim Lee"} }""";
        var before = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{kept}}","{{first}}"]} } } }""";
        var after = $$"""{"url":"identity/conditionalAccess/policies","body":{"conditions":{"users":{"excludeUsers":["{{kept}}","{{second}}"]} } } }""";

        var html = RenderWithMapping(mapping, Res(["update"], before, after, address: "msgraph_resource.p", type: "msgraph_resource", provider: "registry.terraform.io/microsoft/msgraph"));

        html.Should().MatchRegex($"<del><button [^>]*aria-label=\"👤\u00A0John Smith \\({first}\\), show ID\"><code data-wrap=\"words\">👤\u00A0John Smith \\({first}\\)</code></button></del>");
        html.Should().MatchRegex($"<ins><button [^>]*aria-label=\"👤\u00A0John Smith \\({second}\\), show ID\"><code data-wrap=\"words\">👤\u00A0John Smith \\({second}\\)</code></button></ins>");
        html.Should().Contain("<code>👤\u00A0Kim Lee</code>");
        html.Should().Contain("🆔\u00A0Identifiers (3)");
    }

    [Test]
    public void SameNameIds_ShowTheirIds_BeforeAndAfter()
    {
        // The first value is written before the second is seen, so the collision is decided for the whole resource.
        const string first = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        const string second = "8d8d8d8d-8d8d-4d8d-8d8d-8d8d8d8d8d8d";
        var mapping = $$"""{"users":{"{{first}}":"John Smith","{{second}}":"John Smith"} }""";
        var resource = Res(["update"], $$"""{"name":"x","owner_reference":"{{first}}"}""", $$"""{"name":"x","owner_reference":"{{second}}"}""", address: "azurerm_example.x", type: "azurerm_example", provider: "registry.terraform.io/hashicorp/azurerm");

        var html = RenderWithMapping(mapping, resource);

        html.Should().Contain($"John Smith ({first})");
        html.Should().Contain($"John Smith ({second})");
    }

    [Test]
    public void LegendRows_CompareIdsWithoutCase()
    {
        const string id = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        var mapping = $$"""{"users":{"{{id}}":"John Smith"} }""";
        var resource = Res(["update"], $$"""{"name":"x","owner_reference":"{{id}}"}""", $$"""{"name":"x","owner_reference":"{{id.ToUpperInvariant()}}"}""", address: "azurerm_example.x", type: "azurerm_example", provider: "registry.terraform.io/hashicorp/azurerm");

        var html = RenderWithMapping(mapping, resource);

        html.Should().Contain("🆔\u00A0Identifiers (1)");
        html.Should().NotContain("John Smith (");
    }

    [Test]
    public void RoleAssignmentSummary_KeepsNamesWithMarkupCharacters()
    {
        // Markdown and HTML each escape the name in their own way; neither changes it.
        const string principal = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        var mapping = $$"""{"groups":{"{{principal}}":"Ops | Sec \\ <Admins>"} }""";
        var after = $$"""{"scope":"/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-demo","role_definition_name":"Reader","principal_id":"{{principal}}","principal_type":"Group"}""";

        var html = RenderWithMapping(mapping, Res(["create"], null, after, address: "azurerm_role_assignment.ops", type: "azurerm_role_assignment", provider: "registry.terraform.io/hashicorp/azurerm"));

        html.Should().Contain("Ops | Sec \\ &lt;Admins&gt;</code> → <code>🛡️\u00A0Reader</code>");
    }

    [Test]
    public void ValuesWithMarkupCharacters_AreFormattedAndShownExactly()
    {
        var after = """{"name":"a|b `c` <d> & \\e","location":"west|europe","tags_all":"x | y"}""";

        var html = RenderWithMapping("{}", Res(["create"], null, after, address: "azurerm_example.x", type: "azurerm_example", provider: "registry.terraform.io/hashicorp/azurerm"));

        html.Should().Contain("🆔\u00A0a|b `c` &lt;d&gt; &amp; \\e</code>");
        html.Should().Contain("🌍\u00A0west|europe</code>");
        html.Should().Contain("<code>x | y</code>");
    }

    [Test]
    public void ResolvedNameWithMarkupCharacters_IsShownExactlyInCellAndLegend()
    {
        const string id = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        var mapping = $$"""{"users":{"{{id}}":"R&D `ops` | *x*"} }""";

        var html = RenderWithMapping(mapping, Res(["create"], null, $$"""{"owner_reference":"{{id}}"}""", address: "azurerm_example.x", type: "azurerm_example", provider: "registry.terraform.io/hashicorp/azurerm"));

        html.Should().Contain("👤\u00A0R&amp;D `ops` | *x*</code>");
        html.Should().Contain("<tr><td>R&amp;D `ops` | *x*</td>");
    }

    [Test]
    public void UnmappedPrincipal_ShowsItsType()
    {
        var html = RenderWithMapping("{}", Assignment(typeSensitive: false));

        html.Should().Contain("<th scope=\"row\">principal_id</th><td><code>💻\u00A07c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c</code> (Service Principal)</td>");
    }

    [Test]
    public void PrincipalNamedByThePlan_KeepsItsNameAndLegend()
    {
        // Review #12: the type of an unmapped principal must not replace a name that the plan itself knows (feature 147).
        const string principal = """{"object_id":"7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c","display_name":"Ops Pipeline"}""";
        var named = Res(["no-op"], principal, principal, address: "azuread_service_principal.ops", type: "azuread_service_principal", provider: "registry.terraform.io/hashicorp/azuread");

        var html = RenderWithMapping("{}", Assignment(typeSensitive: false), named);

        html.Should().MatchRegex("<th scope=\"row\">principal_id</th><td><button [^>]*aria-label=\"[^\"]*Ops Pipeline, show ID\">");
        html.Should().Contain("🆔\u00A0Identifiers (1)").And.Contain("<td>Ops Pipeline</td><td><code>7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c</code></td>");
    }

    [Test]
    public void SameNameIds_ShowTheirIds_WhenOneIsOnlyInTheSummaryLine()
    {
        // Review #12: the principal does not change, so only the summary line names it.
        const string first = "7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c";
        const string second = "8d8d8d8d-8d8d-4d8d-8d8d-8d8d8d8d8d8d";
        var mapping = $$"""{"users":{"{{first}}":"John Smith","{{second}}":"John Smith"} }""";
        var state = $$"""{"scope":"/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-demo","role_definition_name":"Reader","principal_id":"{{first}}","principal_type":"User","owner_reference":OWNER}""";
        var resource = Res(["update"], state.Replace("OWNER", "null", StringComparison.Ordinal), state.Replace("OWNER", $"\"{second}\"", StringComparison.Ordinal), address: "azurerm_role_assignment.ops", type: "azurerm_role_assignment", provider: "registry.terraform.io/hashicorp/azurerm");

        var html = RenderWithMapping(mapping, resource);

        html.Should().Contain($"John Smith ({first})", because: "the summary line names the principal");
        html.Should().Contain($"John Smith ({second})");
    }

    [Test]
    public void UnmappedPrincipal_WithSensitiveType_DoesNotShowTheType()
    {
        var html = RenderWithMapping("{}", Assignment(typeSensitive: true));

        html.Should().Contain("7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c</code></td>").And.NotContain("Service Principal").And.NotContain("ServicePrincipal").And.NotContain("💻");
    }

    [Test]
    public void KnownAfterApplyReference_ShowsTheResourceNameInACompactChip()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "azurerm-vnet-known-after-apply-plan.json")));

        var html = HtmlTestSupport.Render(plan, mappingPath: null).Html;

        html.Should().MatchRegex("aria-label=\"vnet-new, known after apply, show reference\"><code data-kind=\"unknown\">⏳\u00A0vnet-new</code></button>");
        html.Should().NotContain("(known after apply:", because: "the reference is in the chip's popover");
    }

    private static Resource Assignment(bool typeSensitive)
        => Res(
            ["create"],
            null,
            """{"scope":"/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-demo","role_definition_name":"Reader","principal_id":"7c7c7c7c-7c7c-4c7c-8c7c-7c7c7c7c7c7c","principal_type":"ServicePrincipal"}""",
            address: "azurerm_role_assignment.ops",
            type: "azurerm_role_assignment",
            afterSensitive: typeSensitive ? """{"principal_type":true}""" : null,
            provider: "registry.terraform.io/hashicorp/azurerm");

    private static string RenderWithMapping(string mappingJson, params Resource[] resources)
    {
        var path = Path.Combine(Path.GetTempPath(), $"tfplan2md-171-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, mappingJson);
        try
        {
            var plan = new TerraformPlanParser().Parse(PlanJson(resources));
            return HtmlTestSupport.Render(plan, path).Html;
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string Article(string address)
    {
        var html = DemoHtml.Value;
        var start = html.IndexOf($"data-address=\"{address}\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0, because: $"the demo has {address}");
        var end = html.IndexOf("</article>", start, StringComparison.Ordinal);
        return html[start..end];
    }

    [GeneratedRegex("principal_id</th><td><button type=\"button\" interestfor=\"([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex ChipPopoverRegex();
}
