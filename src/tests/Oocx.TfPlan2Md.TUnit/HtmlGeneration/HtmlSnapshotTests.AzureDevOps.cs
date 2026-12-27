using AwesomeAssertions;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Snapshot tests for the Azure DevOps provider views of the HTML report (§3.7 step 4).
/// Related feature: docs/features/171-html-output/architecture.md (§3.3 provider views).
/// </summary>
public partial class HtmlSnapshotTests
{
    /// <summary>The Azure DevOps mapping of the group and team plans.</summary>
    private static readonly string AzdoMapping = Path.Combine("TestData", "azdo-long-principal-mapping.json");

    /// <summary>
    /// Covers the variable group view: variables matched by name, secret variables, the Key Vault table, on create,
    /// replace and delete.
    /// </summary>
    [Test]
    public void AzureDevOpsVariableGroups_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "azuredevops-variable-groups.json"), mappingPath: null);

        html.Should().Contain("<caption>Variables</caption>", because: "variables are one table")
            .And.Contain("<caption>Key Vault</caption>", because: "Key Vault blocks are a table")
            .And.NotContain("secret_variable", because: "the table claims the variable rows");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azuredevops-variable-groups.html", html);
    }

    /// <summary>Covers the build definition view: variables and the trigger, schedule and repository facts.</summary>
    [Test]
    public void AzureDevOpsBuildDefinitions_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "azuredevops-build-definitions.json"), mappingPath: null);

        html.Should().Contain("aria-label=\"Repository of azuredevops_build_definition.with_all_triggers\"", because: "blocks are facts")
            .And.Contain("<dt>Start time</dt>", because: "hours and minutes read as one time")
            .And.NotContain("schedules[0]", because: "no deep path is left to the attribute table of a created pipeline");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azuredevops-build-definitions.html", html);
    }

    /// <summary>
    /// Covers the member and administrator tables of groups, teams and membership resources, with long descriptors.
    /// </summary>
    [Test]
    public void AzureDevOpsMembers_MatchesSnapshot()
    {
        var html = Render(Path.Combine("TestData", "azuredevops-long-principal-mapping-plan.json"), AzdoMapping);

        html.Should().Contain("aria-label=\"Members of azuredevops_group.engineering\"", because: "members are one table")
            .And.Contain("aria-label=\"Administrators of azuredevops_team.platform_team\"", because: "administrators have their own table")
            .And.Contain("…", because: "an unresolved long descriptor is shortened, with the whole one in a popover");
        SnapshotTestAssertions.AssertMatchesSnapshot("html/azuredevops-members.html", html);
    }
}
