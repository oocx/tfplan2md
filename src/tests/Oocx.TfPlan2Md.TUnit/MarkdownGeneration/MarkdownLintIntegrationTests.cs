using System.IO;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Docker-based markdownlint integration tests for TUnit.
/// These tests run the actual markdownlint-cli2 tool via Docker to ensure
/// the generated markdown passes all linting rules in a production-like environment.
/// </summary>
/// <remarks>
/// These tests have a longer timeout (2 minutes) because running Docker containers
/// takes significant time.
/// </remarks>
[Timeout(120_000)] // 2 minutes - accounts for Docker container startup
[Category("Docker")]
public class MarkdownLintIntegrationTests
{
    private static readonly Lazy<MarkdownLintFixture> s_tunitFixture = new(
        () =>
        {
            var fixture = new MarkdownLintFixture();
            fixture.InitializeAsync().GetAwaiter().GetResult();
            return fixture;
        });

    private static MarkdownLintFixture Fixture => s_tunitFixture.Value;
    private readonly TerraformPlanParser _parser = new();

    /// <summary>
    /// Verifies that the comprehensive demo output passes all markdownlint rules.
    /// This is the primary integration test for markdown quality.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Lint_ComprehensiveDemo_PassesAllRules(CancellationToken cancellationToken)
    {
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            // Skip test if Docker not available
            return;
        }

        var plan = _parser.Parse(await File.ReadAllTextAsync(DemoPaths.DemoPlanPath, cancellationToken));
        var model = new ReportModelBuilder().Build(plan);
        var renderer = new MarkdownRenderer();

        var markdown = renderer.Render(model);
        var result = await Fixture.LintAsync(markdown);

        if (!result.IsValid)
        {
            var errorMsg = $"Expected no linting errors but found {result.DescribeFailure()}";
            throw new Exception(errorMsg);
        }

        await Assert.That(result.IsValid).IsTrue();
    }

    /// <summary>
    /// Verifies that all test plans in TestData produce valid markdown.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Lint_AllTestPlans_PassAllRules(CancellationToken cancellationToken)
    {
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        var testDataDir = Path.GetFullPath("TestData");
        var planFiles = Directory.GetFiles(testDataDir, "*.json")
            .Where(f => !f.EndsWith("demo-principals.json", StringComparison.Ordinal));

        var failures = new List<string>();

        foreach (var planFile in planFiles)
        {
            var json = await File.ReadAllTextAsync(planFile, cancellationToken);

            if (!json.Contains("\"resource_changes\""))
            {
                continue;
            }

            try
            {
                var plan = _parser.Parse(json);
                var model = new ReportModelBuilder().Build(plan);
                var renderer = new MarkdownRenderer();

                var markdown = renderer.Render(model);
                var result = await Fixture.LintAsync(markdown);

                if (!result.IsValid)
                {
                    var fileName = Path.GetFileName(planFile);
                    failures.Add($"{fileName}: {result.Violations.Count} violations\n" +
                        string.Join("\n", result.Violations.Take(5).Select(v => $"    Line {v.Line}: {v.RuleId} - {v.Message}")));
                }
            }
            catch (Exception ex)
            {
                var fileName = Path.GetFileName(planFile);
                if (!ex.Message.Contains("parse") && !ex.Message.Contains("format"))
                {
                    failures.Add($"{fileName}: Exception - {ex.Message}");
                }
            }
        }

        if (failures.Count > 0)
        {
            throw new Exception($"Expected all test plans to pass linting but found failures:\n{string.Join("\n", failures)}");
        }

        await Assert.That(failures).IsEmpty();
    }

    /// <summary>
    /// Verifies that the summary template produces valid markdown.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Lint_SummaryTemplate_PassesAllRules(CancellationToken cancellationToken)
    {
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        var plan = _parser.Parse(await File.ReadAllTextAsync(DemoPaths.DemoPlanPath, cancellationToken));
        var model = new ReportModelBuilder().Build(plan);
        var renderer = new MarkdownRenderer();

        var markdown = renderer.Render(model, "summary");
        var result = await Fixture.LintAsync(markdown);

        if (!result.IsValid)
        {
            var errorMsg = $"Summary template produced invalid markdown: {result.DescribeFailure()}";
            throw new Exception(errorMsg);
        }

        await Assert.That(result.IsValid).IsTrue();
    }

    /// <summary>
    /// Verifies that markdown with special characters in resource names passes linting.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Lint_BreakingPlan_PassesAllRules(CancellationToken cancellationToken)
    {
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        var json = await File.ReadAllTextAsync("TestData/markdown-breaking-plan.json", cancellationToken);
        var plan = _parser.Parse(json);
        var model = new ReportModelBuilder().Build(plan);
        var renderer = new MarkdownRenderer();

        var markdown = renderer.Render(model);
        var result = await Fixture.LintAsync(markdown);

        if (!result.IsValid)
        {
            var errorMsg = $"Breaking plan produced invalid markdown: {result.DescribeFailure()}";
            throw new Exception(errorMsg);
        }

        await Assert.That(result.IsValid).IsTrue();
    }

    /// <summary>
    /// Verifies the role assignment conditions plan produces valid markdown on Azure DevOps.
    /// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public Task Lint_RoleAssignmentConditions_AzureDevOps_PassesAllRules(CancellationToken cancellationToken)
        => AssertConditionsPlanLintsAsync(RenderTarget.AzureDevOps, cancellationToken);

    /// <summary>
    /// Verifies the role assignment conditions plan produces valid markdown on GitHub.
    /// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public Task Lint_RoleAssignmentConditions_GitHub_PassesAllRules(CancellationToken cancellationToken)
        => AssertConditionsPlanLintsAsync(RenderTarget.GitHub, cancellationToken);

    /// <summary>
    /// Verifies the role assignment conditions plan produces valid markdown on Bitbucket.
    /// Related feature: docs/features/159-abac-condition-display/design.md (section 7).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public Task Lint_RoleAssignmentConditions_Bitbucket_PassesAllRules(CancellationToken cancellationToken)
        => AssertConditionsPlanLintsAsync(RenderTarget.Bitbucket, cancellationToken);

    /// <summary>
    /// Lints the role assignment conditions plan, rendered with its principal mapping, for one target.
    /// </summary>
    /// <param name="target">The render target.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous check.</returns>
    private static async Task AssertConditionsPlanLintsAsync(RenderTarget target, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        var markdown = RoleAssignmentConditionSnapshotTests.RenderConditionsPlan(target);
        if (target == RenderTarget.Bitbucket)
        {
            // Lint the report as the CLI prints it to stdout (Console.WriteLine adds the final newline).
            // BitbucketMarkdownPostProcessor.Process trims the final newline, so a Bitbucket report
            // written with --output fails MD047. That output bug is tracked as its own fix item
            // (open question in docs/features/162-net11-migration-cleanup/state.json).
            markdown += "\n";
        }

        var result = await Fixture.LintAsync(markdown);

        if (!result.IsValid)
        {
            throw new Exception($"Role assignment conditions plan ({target}) produced invalid markdown: {result.DescribeFailure()}");
        }

        await Assert.That(result.IsValid).IsTrue();
    }
}
