using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests that the HTML report formats values like the markdown report: semantic icons, readable Azure resource IDs,
/// resolved names with an identifier legend, and provider summary lines.
/// Related feature: docs/features/171-html-output/specification.md (§2.4, values and provider views).
/// </summary>
public class HtmlValueFormattingTests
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

        resource.Should().Contain("<th scope=\"row\">principal_id</th><td><code>👤\u00A0Jane Doe</code></td>");
        resource.Should().Contain("<summary>🆔\u00A0Identifiers (3)</summary>");
        resource.Should().Contain("<tr><td>Jane Doe</td><td><code>00000000-0000-0000-0000-000000000001</code></td><td>mapping: users</td></tr>");
    }

    [Test]
    public void AzureScope_IsReadable()
        => Article("module.security.azurerm_role_assignment.rg_reader")
            .Should().Contain("<td><code>📁\u00A0rg-tfplan2md-demo</code> in subscription <code>🔑\u00A0Production</code></td>");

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

        html.Should().NotContain("api_key");
        html.Should().Contain("<span> — <code>🆔\u00A0vg-updated</code></span>");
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

    private static string Article(string address)
    {
        var html = DemoHtml.Value;
        var start = html.IndexOf($"data-address=\"{address}\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0, because: $"the demo has {address}");
        var end = html.IndexOf("</article>", start, StringComparison.Ordinal);
        return html[start..end];
    }
}
