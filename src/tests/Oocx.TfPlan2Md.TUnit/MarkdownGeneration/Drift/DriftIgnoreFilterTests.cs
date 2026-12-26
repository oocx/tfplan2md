using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting.Drift;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Drift;

/// <summary>
/// Tests applying drift ignore rules and the ignored-drift note (I1, I2, I4, I5, I7, I8, I9).
/// Related feature: docs/features/166-drift-noise-reduction/design.md (section 4).
/// </summary>
public class DriftIgnoreFilterTests
{
    private const string Nbsp = "\u00A0";

    internal static ReportModelBuilderOptions WithRules(params string[] rules)
        => new(DriftIgnoreRules: DriftIgnoreRuleSet.Create(rules.Select(text =>
        {
            DriftIgnoreRule.TryParse(text, out var rule).Should().BeTrue();
            return rule!;
        })));

    private static readonly Resource RepoApi = Res(["update"], "{\"size\":10,\"name\":\"api\"}", "{\"size\":20,\"name\":\"api2\"}", "azuredevops_git_repository.api", "azuredevops_git_repository");
    private static readonly Resource RepoWeb = Res(["update"], "{\"size\":5}", "{\"size\":6}", "azuredevops_git_repository.web", "azuredevops_git_repository");
    private static readonly Resource Project = Res(["update"], "{\"size\":1}", "{\"size\":2}", "azuredevops_project.main", "azuredevops_project");

    [Test]
    public void Apply_TypeAndPathRule_RemovesOnlyMatchingRows()
    {
        var model = BuildModel(PlanJson([], [RepoApi, Project]), WithRules("azuredevops_git_repository.size"));

        model.Drift.Select(group => (group.ResourceType, group.AttributePath)).Should().Equal(
            ("azuredevops_git_repository", "name"),
            ("azuredevops_project", "size"));
    }

    [Test]
    public void Apply_TwoRules_BothApply()
    {
        var model = BuildModel(PlanJson([], [RepoApi, Project]), WithRules("azuredevops_git_repository.size", "azuredevops_project.size"));

        model.Drift.Select(group => group.AttributePath).Should().Equal("name");
    }

    [Test]
    public void Apply_AllRowsIgnored_ResourceHasNoEntryAndAppearsInNote()
    {
        var model = BuildModel(PlanJson([], [RepoWeb, Project]), WithRules("azuredevops_git_repository.size"));

        model.Drift.Should().ContainSingle().Which.Addresses.Should().Equal("azuredevops_project.main");
        model.IgnoredDrift!.Rules.Should().ContainSingle().Which.Addresses.Should().Equal("azuredevops_git_repository.web");
    }

    [Test]
    public void Apply_CollectionPathRule_DropsOnlyThatPath()
    {
        var resource = Res(["update"], "{\"a\":" + L("1") + ",\"b\":" + L("1") + "}", "{\"a\":" + L("1", "2") + ",\"b\":" + L("1", "2") + "}");

        var model = BuildModel(PlanJson([], [resource]), WithRules("example_resource.a"));

        model.CollectionDrift.Should().ContainSingle().Which.Paths.Select(path => path.Path).Should().Equal("b");
    }

    [Test]
    public void Apply_LastCollectionPathIgnored_DropsEntry()
    {
        var resource = Res(["update"], "{\"a\":" + L("1") + "}", "{\"a\":" + L("1", "2") + "}");

        var model = BuildModel(PlanJson([], [resource]), WithRules("example_resource.a"));

        model.CollectionDrift.Should().BeEmpty();
        model.IgnoredDrift.Should().NotBeNull();
    }

    [Test]
    public void Apply_TwoRulesMatchSameRow_BothListedInNote()
    {
        var model = BuildModel(PlanJson([], [RepoWeb]), WithRules("*.size", "azuredevops_git_repository.size"));

        model.IgnoredDrift!.Rules.Select(rule => rule.Rule).Should().Equal("*.size", "azuredevops_git_repository.size");
        model.IgnoredDrift.ResourceCount.Should().Be(1);
    }

    [Test]
    public void Build_RuleMatchingNothing_NoNote()
    {
        var model = BuildModel(PlanJson([], [Project]), WithRules("azuredevops_git_repository.size"));

        model.IgnoredDrift.Should().BeNull();
        model.Drift.Should().ContainSingle();
    }

    [Test]
    public void Build_WithDriftIgnore_PlannedChangesIdentical()
    {
        var planned = Res(["update"], "{\"size\":10}", "{\"size\":30}", "azuredevops_git_repository.api", "azuredevops_git_repository");
        var plan = PlanJson([planned], [RepoApi]);

        // The metadata line contains the time, which can change between the two renderings.
        var without = Render(plan, new ReportModelBuilderOptions(HideMetadata: true));
        var with = Render(plan, WithRules("azuredevops_git_repository.size") with { HideMetadata = true });

        var plannedSection = (string markdown) => markdown[..markdown.IndexOf("## 🌀", StringComparison.Ordinal)];
        plannedSection(with).Should().Be(plannedSection(without));
        plannedSection(with).Should().Contain("30");
    }

    [Test]
    public void Render_IgnoredNote_ListsRuleCountAndAddresses()
    {
        var markdown = Render(PlanJson([], [RepoApi, RepoWeb, Project]), WithRules("*.etag", "azuredevops_git_repository.size"));

        markdown.Should().Contain(
            $"<details><summary>🔕{Nbsp}2 resources with ignored drift</summary>\n\n" +
            "- <code>azuredevops_git_repository.size</code> — 2 resources: <code>azuredevops_git_repository.api</code>, <code>azuredevops_git_repository.web</code>\n\n" +
            "</details>");
        markdown.Should().NotContain("*.etag");
        markdown.IndexOf("🔕", StringComparison.Ordinal).Should().BeGreaterThan(markdown.IndexOf("azuredevops_project resources", StringComparison.Ordinal));
    }

    [Test]
    public void Render_AllDriftIgnored_ShowsHeadingAndNoteOnly()
    {
        var markdown = Render(PlanJson([], [RepoWeb]), WithRules("azuredevops_git_repository.size"));

        markdown.Should().Contain($"## 🌀{Nbsp}Drift Detected");
        markdown.Should().Contain($"🔕{Nbsp}1 resource with ignored drift");
        markdown.Should().Contain("— 1 resource: <code>azuredevops_git_repository.web</code>");
        markdown.Should().NotContain("🌀" + Nbsp + "1 ");
    }

    [Test]
    public void Build_DriftNoneWithRules_OmitsSection()
    {
        var options = WithRules("azuredevops_git_repository.size") with { DriftDisplayMode = DriftDisplayMode.None };

        var markdown = Render(PlanJson([], [RepoWeb]), options);

        markdown.Should().NotContain("Drift Detected").And.NotContain("🔕");
    }
}
