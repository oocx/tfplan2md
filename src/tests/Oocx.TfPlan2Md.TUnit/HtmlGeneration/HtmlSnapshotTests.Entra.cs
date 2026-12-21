using AwesomeAssertions;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Snapshot tests for the Azure AD and Microsoft Graph provider views of the HTML report (§3.7 step 4).
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views).
/// </summary>
public partial class HtmlSnapshotTests
{
    /// <summary>The principal mapping of the Azure AD and Microsoft Graph view plans.</summary>
    private static readonly string EntraMapping = Path.Combine("TestData", "Html", "azuread-views-principals.json");

    /// <summary>
    /// Covers every azuread resource type: the member table of a group with inline and separate members, names, members
    /// known after apply and masked values; no specialised-view notice.
    /// </summary>
    [Test]
    public void AzureAdResources_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "Html", "azuread-views-plan.json"), EntraMapping);

        html.Should().Contain("aria-label=\"Members of azuread_group.platform\"", because: "the members are one table")
            .And.Contain("azuread_group_member.platform_pipeline", because: "separate memberships say what manages them")
            .And.NotContain("Specialised view not yet available", because: "azuread resources have an HTML view");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azuread-resources.html", html);
    }

    /// <summary>
    /// Covers <c>msgraph_resource</c> and <c>msgraph_update_resource</c> on create, update, replace and delete: the body
    /// with grouped paths and a list table, masked body values and the provider settings.
    /// </summary>
    [Test]
    public void MsGraphResources_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "Html", "msgraph-views-plan.json"), EntraMapping);

        html.Should().Contain("aria-label=\"Body of msgraph_resource.require_mfa\"", because: "the body has its own section")
            .And.Contain("aria-label=\"appRoles of msgraph_resource.app\"", because: "a list of simple objects is a table")
            .And.Contain("<strong>Provider settings</strong>", because: "the settings are facts, as in markdown")
            .And.NotContain("Other settings", because: "no setting is left to the generic table")
            .And.NotContain("Specialised view not yet available", because: "msgraph resources have an HTML view");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/msgraph-resources.html", html);
    }
}
