using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Drift;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests the drift ignore rule form and matching (I3, I10).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 4).
/// </summary>
public class DriftIgnoreRuleTests
{
    private static DriftIgnoreRule Parse(string text)
    {
        DriftIgnoreRule.TryParse(text, out var rule).Should().BeTrue();
        return rule!;
    }

    [Test]
    public void TryParse_ValidRule_KeepsTextAndType()
    {
        var rule = Parse("azuredevops_build_definition.repository[*].branch_name");

        rule.Text.Should().Be("azuredevops_build_definition.repository[*].branch_name");
        rule.ResourceType.Should().Be("azuredevops_build_definition");
    }

    [Test]
    [Arguments("size")]
    [Arguments(".size")]
    [Arguments("azuredevops_git_repository.")]
    [Arguments("a..b")]
    [Arguments("t.a..b")]
    [Arguments("t.a[0")]
    [Arguments("t.a[\"x]")]
    [Arguments("t.a]")]
    [Arguments("t.a[]")]
    [Arguments("t.a[x]")]
    [Arguments("t.[0]")]
    [Arguments("t.a.")]
    [Arguments("")]
    [Arguments("   .size")]
    [Arguments("t[0.size")]
    [Arguments("t\".size")]
    [Arguments("t x.size")]
    [Arguments("t.a\"b")]
    [Arguments("t.a\"")]
    public void TryParse_InvalidRule_ReturnsFalse(string text)
    {
        DriftIgnoreRule.TryParse(text, out var rule).Should().BeFalse();
        rule.Should().BeNull();
    }

    [Test]
    public void Matches_ExactTypeAndPath_Matches()
    {
        Parse("azuredevops_git_repository.size").Matches("azuredevops_git_repository", "size").Should().BeTrue();
    }

    [Test]
    public void Matches_OtherType_DoesNotMatch()
    {
        Parse("azuredevops_git_repository.size").Matches("azuredevops_project", "size").Should().BeFalse();
    }

    [Test]
    public void Matches_WildcardType_MatchesEveryType()
    {
        var rule = Parse("*.etag");

        rule.Matches("azurerm_storage_account", "etag").Should().BeTrue();
        rule.Matches("azuread_group", "etag").Should().BeTrue();
    }

    [Test]
    public void Matches_WildcardIndex_MatchesNumericIndex()
    {
        Parse("azuredevops_build_definition.repository[*].branch_name")
            .Matches("azuredevops_build_definition", "repository[0].branch_name").Should().BeTrue();
    }

    [Test]
    public void Matches_WildcardIndex_MatchesQuotedKey()
    {
        Parse("azurerm_route_table.route[*].address_prefix")
            .Matches("azurerm_route_table", "route[\"route-b\"].address_prefix").Should().BeTrue();
    }

    [Test]
    public void Matches_WildcardIndex_DoesNotMatchBareName()
    {
        Parse("t.tags[*]").Matches("t", "tags.owner").Should().BeFalse();
    }

    [Test]
    public void Matches_ParentPath_MatchesDescendants()
    {
        var rule = Parse("azurerm_storage_account.tags");

        rule.Matches("azurerm_storage_account", "tags.owner").Should().BeTrue();
        rule.Matches("azurerm_storage_account", "tags").Should().BeTrue();
        rule.Matches("azurerm_storage_account", "tags_all.owner").Should().BeFalse();
    }

    [Test]
    public void Matches_DifferentCase_DoesNotMatch()
    {
        Parse("azuredevops_git_repository.Size").Matches("azuredevops_git_repository", "size").Should().BeFalse();
        Parse("AzureDevOps_git_repository.size").Matches("azuredevops_git_repository", "size").Should().BeFalse();
    }

    [Test]
    public void Matches_PartialSegment_DoesNotMatch()
    {
        Parse("t.tags.own").Matches("t", "tags.owner").Should().BeFalse();
    }

    [Test]
    public void Matches_SpecificIndex_MatchesOnlyThatIndex()
    {
        var rule = Parse("t.repository[0].branch_name");

        rule.Matches("t", "repository[0].branch_name").Should().BeTrue();
        rule.Matches("t", "repository[1].branch_name").Should().BeFalse();
    }

    [Test]
    public void TryParse_EscapedQuotedKey_ParsesAndMatches()
    {
        var rule = Parse("azurerm_route_table.route[\"a\\\"b\"]");

        rule.Matches("azurerm_route_table", "route[\"a\\\"b\"].next_hop_type").Should().BeTrue();
        rule.Matches("azurerm_route_table", "route[\"a\"].next_hop_type").Should().BeFalse();
    }

    [Test]
    public void Matches_UnparseableRowPath_DoesNotMatch()
    {
        Parse("t.a").Matches("t", "a[").Should().BeFalse();
    }
}
