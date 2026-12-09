using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Providers;
using Oocx.TfPlan2Md.Providers.AzureDevOps;
using Oocx.TfPlan2Md.RenderTargets;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Providers.AzureDevOps;

/// <summary>
/// Rendering tests verifying attribute completeness for <c>azuredevops_build_definition</c>.
/// Related issue: https://github.com/oocx/tfplan2md/issues/695.
/// </summary>
public class AzureDevOpsBuildDefinitionTests
{
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that <c>azuredevops_build_definition</c> renders <c>project_id</c>, <c>revision</c>,
    /// <c>variable_groups</c>, <c>features</c>, <c>build_completion_trigger</c>, <c>github_enterprise_url</c>,
    /// large variable values routed to <c>Large values</c>, object schedule branch filters, PR trigger
    /// <c>comment_required</c>, and before/after diffs for updated triggers and repositories.
    /// Related issue: https://github.com/oocx/tfplan2md/issues/695.
    /// </summary>
    [Test]
    public void Render_BuildDefinitionWithGithubEnterpriseUrlLargeVarAndChangedTrigger_RendersAll()
    {
        var largeVar = "export A=1\nexport B=2\n" + new string('b', 110);
        var planJson = $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "azuredevops_build_definition.create_full",
              "mode": "managed",
              "type": "azuredevops_build_definition",
              "name": "create_full",
              "provider_name": "registry.terraform.io/microsoft/azuredevops",
              "change": {
                "actions": ["create"],
                "before": null,
                "after": {
                  "name": "Full Pipeline",
                  "path": "\\Platform",
                  "project_id": "11111111-1111-1111-1111-111111111111",
                  "revision": 7,
                  "variable_groups": [101, 202],
                  "features": [{"skip_first_run": false}],
                  "build_completion_trigger": [{"build_definition_id": 55, "branch_filter": [{"include": ["main"]}]}],
                  "agent_pool_name": "Azure Pipelines",
                  "queue_status": "enabled",
                  "variable": [
                    {
                      "name": "BUILD_SCRIPT",
                      "value": "{{largeVar.Replace("\n", "\\n")}}",
                      "is_secret": false,
                      "allow_override": true
                    }
                  ],
                  "pull_request_trigger": [
                    {
                      "use_yaml": false,
                      "override": ["main"],
                      "forks": {
                        "enabled": true,
                        "share_secrets": false
                      },
                      "comment_required": "CommunityMembers"
                    }
                  ],
                  "schedules": [
                    {
                      "branch_filter": [
                        {
                          "include": ["main", "release/*"],
                          "exclude": ["refs/heads/experimental"]
                        }
                      ],
                      "days_to_build": ["Mon"],
                      "schedule_only_with_changes": true,
                      "start_hours": 4,
                      "start_minutes": 15,
                      "time_zone": "UTC"
                    }
                  ],
                  "repository": [
                    {
                      "repo_type": "GitHubEnterprise",
                      "repo_id": "org/enterprise-app",
                      "branch_name": "refs/heads/main",
                      "yml_path": "ci.yml",
                      "report_build_status": true,
                      "service_connection_id": "33333333-3333-3333-3333-333333333333",
                      "github_enterprise_url": "https://github.enterprise.local"
                    }
                  ]
                },
                "after_unknown": {}
              }
            },
            {
              "address": "azuredevops_build_definition.update_triggers",
              "mode": "managed",
              "type": "azuredevops_build_definition",
              "name": "update_triggers",
              "provider_name": "registry.terraform.io/microsoft/azuredevops",
              "change": {
                "actions": ["update"],
                "before": {
                  "name": "Updated Pipeline",
                  "path": "\\OldPath",
                  "variable": [],
                  "ci_trigger": [{"use_yaml": false, "override": ["develop"]}],
                  "repository": [
                    {
                      "repo_type": "TfsGit",
                      "repo_id": "old-repo-id",
                      "branch_name": "refs/heads/develop",
                      "yml_path": "old-ci.yml",
                      "report_build_status": false,
                      "service_connection_id": "",
                      "github_enterprise_url": ""
                    }
                  ]
                },
                "after": {
                  "name": "Updated Pipeline",
                  "path": "\\NewPath",
                  "variable": [],
                  "ci_trigger": [{"use_yaml": true, "override": ["main"]}],
                  "repository": [
                    {
                      "repo_type": "TfsGit",
                      "repo_id": "new-repo-id",
                      "branch_name": "refs/heads/main",
                      "yml_path": "new-ci.yml",
                      "report_build_status": true,
                      "service_connection_id": "",
                      "github_enterprise_url": ""
                    }
                  ]
                },
                "after_unknown": {}
              }
            }
          ]
        }
        """;

        var markdown = RenderPlan(planJson, RenderTarget.GitHub);

        markdown.Should().Contain("project_id");
        markdown.Should().Contain("11111111-1111-1111-1111-111111111111");
        markdown.Should().Contain("revision");
        markdown.Should().Contain("variable_groups");
        markdown.Should().Contain("skip_first_run");
        markdown.Should().Contain("build_completion_trigger");
        markdown.Should().Contain("https://github.enterprise.local");
        markdown.Should().Contain("CommunityMembers");
        markdown.Should().Contain("share_secrets");
        markdown.Should().Contain("release/*");
        markdown.Should().Contain("refs/heads/experimental");
        markdown.Should().Contain("(see Large values)");
        markdown.Should().Contain("Large values:");
        markdown.Should().Contain(new string('b', 110));

        // Update block preserves before & after values for path, ci_trigger, and repository.
        markdown.Should().Contain("OldPath");
        markdown.Should().Contain("NewPath");
        markdown.Should().Contain("develop");
        markdown.Should().Contain("old-repo-id");
        markdown.Should().Contain("new-repo-id");
        markdown.Should().Contain("old-ci.yml");
        markdown.Should().Contain("new-ci.yml");
    }

    /// <summary>
    /// Regression test for #716: Terraform marks the whole <c>variable</c> set sensitive, so generic
    /// name matching is off. Removing two variables from the middle of the set must be summarised by
    /// variable name, like the variables table, not by shifted <c>variable[n]</c> paths.
    /// </summary>
    [Test]
    public void Render_BuildDefinitionVariablesRemovedWithListLevelSensitivity_SummaryNamesRemovedVariables()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-build-definition-variable-removal-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("2\u00A0🔧\u00A0❌\u00A0variable <code>foo</code>, ❌\u00A0variable <code>my_secret</code>");
        summary.Should().NotContain("variable[");
    }

    /// <summary>
    /// Regression test for #716: a changed non-variable attribute stays in the summary next to the
    /// name-matched variable entries.
    /// </summary>
    [Test]
    public void Render_BuildDefinitionPathAndVariablesChangedWithListLevelSensitivity_SummaryKeepsAttributeAndNamesVariables()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-build-definition-variable-mixed-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("4\u00A0🔧\u00A0path, 🔄\u00A0variable <code>alpha</code>, ❌\u00A0variable <code>foo</code>, +1 more");
        summary.Should().NotContain("variable[");
    }

    /// <summary>
    /// Regression test for #716: a name-matched <c>jobs</c> list must not turn off the variable summary
    /// for a list-level sensitive <c>variable</c> set; the job keeps its name-matched entry.
    /// </summary>
    [Test]
    public void Render_BuildDefinitionJobsAndVariablesChangedWithListLevelSensitivity_SummaryNamesJobAndVariables()
    {
        var markdown = RenderPlan(File.ReadAllText("TestData/azuredevops-build-definition-jobs-and-variables-plan.json"), RenderTarget.GitHub);

        var summary = SummaryLine(markdown);
        summary.Should().Contain("5\u00A0🔧\u00A0🔄\u00A0jobs <code>Build</code>, path, 🔄\u00A0variable <code>alpha</code>, +2 more");
        summary.Should().NotContain("variable[");
    }

    /// <summary>
    /// Returns the resource's <c>&lt;summary&gt;</c> line, so assertions cover the summary and not the variables table.
    /// </summary>
    private static string SummaryLine(string markdown)
        => markdown.Split('\n').Single(line => line.StartsWith("<summary>", StringComparison.Ordinal) && line.Contains("🔧", StringComparison.Ordinal));

    private string RenderPlan(string planJson, RenderTarget target)
    {
        var plan = _parser.Parse(planJson);
        var providerRegistry = new ProviderRegistry();
        providerRegistry.RegisterProvider(new AzureDevOpsModule());
        var contributions = providerRegistry.CreateContributionSet();

        var model = new ReportModelBuilder(
            new ReportModelBuilderOptions(RenderTarget: target),
            new ReportModelBuilderServices(
                ProviderRegistry: providerRegistry,
                ProviderContributions: contributions,
                IconProviderRegistry: contributions.CreateIconProviderRegistry())).Build(plan);

        var renderer = new MarkdownRenderer(
            providerRegistry: providerRegistry,
            providerContributions: contributions,
            valueFormatterRegistry: contributions.CreateValueFormatterRegistry(),
            iconProviderRegistry: contributions.CreateIconProviderRegistry());

        return renderer.Render(model);
    }
}
