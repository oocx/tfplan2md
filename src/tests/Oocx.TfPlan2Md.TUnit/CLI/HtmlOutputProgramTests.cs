using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// End-to-end tests for the HTML output options: one model feeds both outputs, the markdown report does not change
/// when an HTML report is added, both files exist before exit code 10, and rejected combinations fail before input
/// is read.
/// Related feature: docs/features/171-html-output/specification.md (§2.3).
/// </summary>
[NotInParallel("CLI")]
public class HtmlOutputProgramTests
{
    private static readonly string Plan = Path.Combine("TestData", "minimal-plan.json");
    private static readonly string Sarif = Path.Combine("TestData", "valid-sarif.sarif");

    [Test]
    public async Task Run_FormatHtml_WritesTheHtmlDocumentOnly()
    {
        using var directory = new TemporaryDirectory();
        var html = directory.PathOf("report.html");

        var (exitCode, stdOut, _) = await ProgramMainTests.RunMainAsync([Plan, "--format", "html", "-o", html, "--report-title", "Plan <1>"]);

        exitCode.Should().Be(0);
        File.ReadAllText(html).Should().StartWith("<!DOCTYPE html>").And.Contain("<title>Plan &lt;1&gt;</title>");
        stdOut.Should().Be("##vso[task.setvariable variable=tfplan2md_haschanges]true" + Environment.NewLine, because: "the Azure DevOps variable is format-independent (171 specification §2.4)");
    }

    [Test]
    public async Task Run_FormatHtmlWithoutOutputFile_WritesHtmlToStdoutWithoutVariable()
    {
        var (exitCode, stdOut, _) = await ProgramMainTests.RunMainAsync([Plan, "--format", "html"]);

        exitCode.Should().Be(0);
        stdOut.Should().StartWith("<!DOCTYPE html>").And.NotContain("##vso");
    }

    [Test]
    public async Task Run_MarkdownToStdoutAndHtmlFile_KeepsTheVariableOutOfTheMarkdown()
    {
        using var directory = new TemporaryDirectory();
        var html = directory.PathOf("report.html");

        var (exitCode, stdOut, _) = await ProgramMainTests.RunMainAsync([Plan, "--html-output", html]);

        exitCode.Should().Be(0);
        stdOut.Should().Contain("# Terraform Plan Report").And.NotContain("##vso");
        File.ReadAllText(html).Should().StartWith("<!DOCTYPE html>");
    }

    [Test]
    public async Task Run_BothOutputsToFiles_EmitsTheVariableOnce()
    {
        using var directory = new TemporaryDirectory();

        var (exitCode, stdOut, _) = await ProgramMainTests.RunMainAsync([Plan, "-o", directory.PathOf("c.md"), "--html-output", directory.PathOf("r.html")]);

        exitCode.Should().Be(0);
        stdOut.Should().Be("##vso[task.setvariable variable=tfplan2md_haschanges]true" + Environment.NewLine);
    }

    [Test]
    public async Task Run_HtmlOutputNextToMarkdown_LeavesTheMarkdownReportUnchanged()
    {
        using var directory = new TemporaryDirectory();
        var alone = directory.PathOf("alone.md");
        var both = directory.PathOf("both.md");
        var html = directory.PathOf("report.html");

        (await ProgramMainTests.RunMainAsync([Plan, "--hide-metadata", "--render-target", "github", "-o", alone])).ExitCode.Should().Be(0);
        (await ProgramMainTests.RunMainAsync([Plan, "--hide-metadata", "--render-target", "github", "-o", both, "--html-output", html])).ExitCode.Should().Be(0);

        File.ReadAllText(both).Should().Be(File.ReadAllText(alone));
        File.ReadAllText(html).Should().StartWith("<!DOCTYPE html>");
    }

    [Test]
    public async Task Run_CodeAnalysisThresholdMet_WritesBothFilesBeforeExitCode10()
    {
        using var directory = new TemporaryDirectory();
        var markdown = directory.PathOf("comment.md");
        var html = directory.PathOf("report.html");

        var (exitCode, _, _) = await ProgramMainTests.RunMainAsync([
            Plan, "--code-analysis-results", Sarif, "--fail-on-static-code-analysis-errors", "high", "-o", markdown, "--html-output", html]);

        exitCode.Should().Be(10);
        File.Exists(markdown).Should().BeTrue();
        File.Exists(html).Should().BeTrue();
    }

    [Test]
    public async Task Run_RejectedCombinationWithoutInputFile_FailsWithoutReadingStdin()
    {
        var (exitCode, stdOut, stdErr) = await ProgramMainTests.RunMainAsync(["--format", "html", "--show-sensitive"]);

        exitCode.Should().Be(1);
        stdErr.Should().Contain("--show-sensitive cannot be combined with HTML output");
        stdOut.Should().BeEmpty();
    }
}
