using System.Globalization;
using System.IO;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;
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

    /// <summary>
    /// Rule violations that <see cref="Lint_AllTestPlans_PassAllRules"/> tolerates per plan, until the
    /// rendering fix tracked as an open question in docs/features/162-net11-migration-cleanup/state.json lands.
    /// They surfaced when the lint tests started linting real input (the old stdin argument linted 0 files).
    /// Any other rule fails the test, and so does an entry whose rule no longer occurs, so the list only shrinks.
    /// </summary>
    private static readonly Dictionary<string, string[]> s_knownViolationsByPlan = new(StringComparer.Ordinal)
    {
        ["azapi-special-chars-plan.json"] = ["MD059"],
        ["known-after-apply-all-scenarios-plan.json"] = ["MD036"],
    };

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
    /// Every plan is rendered first and the reports are linted in one container run.
    /// Related feature: docs/features/162-net11-migration-cleanup/design.md (D3).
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
            .Where(f => !f.EndsWith("demo-principals.json", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        var failures = new List<string>();
        var reports = new Dictionary<string, string>(StringComparer.Ordinal);
        var planByReport = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var planFile in planFiles)
        {
            var json = await File.ReadAllTextAsync(planFile, cancellationToken);

            if (!json.Contains("\"resource_changes\""))
            {
                continue;
            }

            var fileName = Path.GetFileName(planFile);
            try
            {
                var plan = _parser.Parse(json);
                var model = new ReportModelBuilder().Build(plan);
                var renderer = new MarkdownRenderer();

                var reportName = Path.GetFileNameWithoutExtension(planFile) + ".md";
                reports[reportName] = renderer.Render(model);
                planByReport[reportName] = fileName;
            }
            catch (Exception ex)
            {
                if (!ex.Message.Contains("parse") && !ex.Message.Contains("format"))
                {
                    failures.Add($"{fileName}: Exception - {ex.Message}");
                }
            }
        }

        await Assert.That(reports.Count).IsGreaterThan(0);

        var result = await Fixture.LintFilesAsync(reports);
        var parsedViolationCount = result.ViolationsByFile.Values.Sum(violations => violations.Count);
        var reportedErrorCount = MarkdownLintOutputParser.ParseErrorCount(result.StdOut + "\n" + result.StdErr);

        if (result.LintedFileCount != reports.Count)
        {
            failures.Add($"markdownlint linted {result.LintedFileCount?.ToString(CultureInfo.InvariantCulture) ?? "an unknown number of"} " +
                $"file(s), expected {reports.Count}. Raw output:\n{result.StdOut}\n{result.StdErr}");
        }
        else if (result.ExitCode != 0 && result.ViolationsByFile.Count == 0)
        {
            failures.Add($"markdownlint exited with code {result.ExitCode} but no violation could be parsed. " +
                $"Raw output:\n{result.StdOut}\n{result.StdErr}");
        }
        else if (reportedErrorCount != parsedViolationCount)
        {
            failures.Add($"markdownlint reported {reportedErrorCount?.ToString(CultureInfo.InvariantCulture) ?? "an unknown number of"} " +
                $"error(s) but {parsedViolationCount} violation line(s) were parsed. Raw output:\n{result.StdOut}\n{result.StdErr}");
        }

        var violationsByPlan = result.ViolationsByFile.ToDictionary(
            entry => planByReport.GetValueOrDefault(entry.Key, entry.Key),
            entry => entry.Value,
            StringComparer.Ordinal);

        foreach (var (planName, allViolations) in violationsByPlan.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var known = s_knownViolationsByPlan.GetValueOrDefault(planName, []);
            var violations = allViolations.Where(v => !known.Contains(v.RuleId, StringComparer.Ordinal)).ToList();
            if (violations.Count > 0)
            {
                failures.Add($"{planName}: {violations.Count} violations\n" +
                    string.Join("\n", violations.Take(5).Select(v => $"    Line {v.Line}: {v.RuleId} - {v.Message}")));
            }
        }

        foreach (var (planName, knownRules) in s_knownViolationsByPlan)
        {
            var found = violationsByPlan.GetValueOrDefault(planName, []);
            foreach (var rule in knownRules.Where(rule => !found.Any(v => v.RuleId == rule)))
            {
                failures.Add($"{planName}: known {rule} violation no longer occurs; remove it from s_knownViolationsByPlan.");
            }
        }

        if (failures.Count > 0)
        {
            throw new Exception($"Expected all test plans to pass linting but found failures:\n{string.Join("\n", failures)}");
        }

        await Assert.That(result.LintedFileCount).IsEqualTo(reports.Count);
        await Assert.That(failures).IsEmpty();
    }

    /// <summary>
    /// Verifies the batch lint reports a violation under the broken file only and counts both files.
    /// Covers the read-only mount, its file permissions and the multi-file parsing end to end.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task LintFilesAsync_OneFileWithViolation_ReportsViolationUnderThatFileOnly(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["clean.md"] = "# Clean\n\nText\n",
            ["broken.md"] = "# Broken\n\n\nText\n",
        };

        var result = await Fixture.LintFilesAsync(files);

        await Assert.That(result.LintedFileCount).IsEqualTo(2);
        await Assert.That(result.ExitCode).IsNotEqualTo(0);
        await Assert.That(result.ViolationsByFile.Keys).IsEquivalentTo(["broken.md"]);
        await Assert.That(result.ViolationsByFile["broken.md"].Select(v => v.RuleId)).Contains("MD012");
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
    /// Verifies identity resolution output (legends in resource and drift entries, name-only cells, msgraph summary
    /// additions) lints cleanly on Azure DevOps, GitHub, and Bitbucket targets.
    /// Related feature: docs/features/147-guid-display-name-resolution/design.md (Task 19).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Lint_IdentityResolutionSnapshots_GitHubAzureDevOpsBitbucket_Pass(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        // The comprehensive demo is not linted for Bitbucket: its "_No attribute changes._" lines fail MD049 on that
        // target with or without identity resolution (an existing defect outside this feature).
        (string PlanFile, string MappingFile, bool Bitbucket)[] fixtures =
        [
            ("TestData/identity-resolution-plan.json", "TestData/identity-resolution-principals.json", true),
            (DemoPaths.DemoPlanPath, DemoPaths.DemoPrincipalsPath, false),
            ("TestData/azuredevops-long-principal-mapping-plan.json", "TestData/azdo-long-principal-mapping.json", true)
        ];

        var failures = new List<string>();

        foreach (var (planFile, mappingFile, bitbucket) in fixtures)
        {
            var plan = _parser.Parse(await File.ReadAllTextAsync(planFile, cancellationToken));
            RenderTarget[] targets = bitbucket
                ? [RenderTarget.AzureDevOps, RenderTarget.GitHub, RenderTarget.Bitbucket]
                : [RenderTarget.AzureDevOps, RenderTarget.GitHub];
            foreach (var target in targets)
            {
                var (_, markdown, _) = AttributeCompletenessTestSupport.RenderWithCliPipeline(
                    plan,
                    Path.GetFullPath(mappingFile),
                    "--render-target",
                    target.ToString().ToLowerInvariant());
                if (target == RenderTarget.Bitbucket)
                {
                    // As in the feature 163 test: lint the report as the CLI prints it to stdout.
                    markdown = BitbucketMarkdownPostProcessor.Process(markdown) + "\n";
                }

                var result = await Fixture.LintAsync(markdown);
                if (!result.IsValid)
                {
                    failures.Add($"{Path.GetFileName(planFile)} ({target}):\n" +
                        string.Join("\n", result.Violations.Select(v => $"  Line {v.Line}: {v.RuleId} - {v.Message}")));
                }
            }
        }

        if (failures.Count > 0)
        {
            throw new Exception("Identity resolution lint failures:\n" + string.Join("\n", failures));
        }

        await Assert.That(failures).IsEmpty();
    }

    /// <summary>
    /// Verifies the Feature 163 snapshot fixtures lint cleanly on Azure DevOps, GitHub, and Bitbucket targets.
    /// Related feature: docs/features/163-complete-attribute-rendering/design.md.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task Lint_Feature163Snapshots_AzureDevOpsGitHubAndBitbucket_Pass(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        (string PlanFile, string? MappingFile)[] fixtures =
        [
            ("TestData/azuredevops-long-principal-mapping-plan.json", "TestData/azdo-long-principal-mapping.json"),
            ("TestData/nsg-multi-address-prefixes-plan.json", null),
            ("TestData/role-assignment-condition-large-attrs-plan.json", null),
            ("TestData/route-table-mostly-unchanged-plan.json", null)
        ];

        RenderTarget[] targets = [RenderTarget.AzureDevOps, RenderTarget.GitHub, RenderTarget.Bitbucket];
        var failures = new List<string>();

        foreach (var (planFile, mappingFile) in fixtures)
        {
            var plan = _parser.Parse(await File.ReadAllTextAsync(planFile, cancellationToken));
            foreach (var target in targets)
            {
                var targetFlag = target.ToString().ToLowerInvariant();
                var (_, markdown, _) = AttributeCompletenessTestSupport.RenderWithCliPipeline(
                    plan,
                    mappingFile is null ? null : Path.GetFullPath(mappingFile),
                    "--render-target",
                    targetFlag);
                if (target == RenderTarget.Bitbucket)
                {
                    // Lint the report as the CLI prints it to stdout (Console.WriteLine adds the final newline).
                    // BitbucketMarkdownPostProcessor.Process trims the final newline, so a Bitbucket report
                    // written with --output fails MD047. That output bug is tracked as its own fix item
                    // (open question in docs/features/162-net11-migration-cleanup/state.json).
                    markdown = BitbucketMarkdownPostProcessor.Process(markdown) + "\n";
                }

                var result = await Fixture.LintAsync(markdown);
                if (!result.IsValid)
                {
                    failures.Add($"{Path.GetFileName(planFile)} ({target}):\n" +
                        string.Join("\n", result.Violations.Select(v => $"  Line {v.Line}: {v.RuleId} - {v.Message}")));
                }
            }
        }

        if (failures.Count > 0)
        {
            throw new Exception("Feature 163 snapshot lint failures:\n" + string.Join("\n", failures));
        }

        await Assert.That(failures).IsEmpty();
    }

    /// <summary>
    /// Verifies the drift ignore snapshot output, rendered with rules from a file and from the option, lints cleanly.
    /// Related feature: docs/features/166-drift-noise-reduction/design.md (O5).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public Task Lint_DriftIgnoreSnapshot_PassesAllRules(CancellationToken cancellationToken)
        => AssertLintsAsync("drift-ignore", DriftNoiseReductionSnapshotTests.RenderDriftIgnore, cancellationToken);

    /// <summary>
    /// Verifies the drift noise reduction snapshot output, rendered with every provider so parent collections are
    /// classified, lints cleanly. <see cref="Lint_AllTestPlans_PassAllRules"/> renders the same plan without providers.
    /// Related feature: docs/features/166-drift-noise-reduction/design.md (O5).
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public Task Lint_DriftNoiseReductionSnapshot_PassesAllRules(CancellationToken cancellationToken)
        => AssertLintsAsync("drift-noise-reduction", DriftNoiseReductionSnapshotTests.RenderDriftNoiseReduction, cancellationToken);

    /// <summary>
    /// Lints the Markdown one render function produces.
    /// </summary>
    /// <param name="name">The name reported on failure.</param>
    /// <param name="render">Renders the Markdown.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous check.</returns>
    private static async Task AssertLintsAsync(string name, Func<string> render, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Fixture.IsDockerAvailable || !Fixture.ImageReady)
        {
            return;
        }

        var result = await Fixture.LintAsync(render());
        if (!result.IsValid)
        {
            throw new Exception($"The {name} snapshot output produced invalid markdown: {result.DescribeFailure()}");
        }

        await Assert.That(result.IsValid).IsTrue();
    }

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
