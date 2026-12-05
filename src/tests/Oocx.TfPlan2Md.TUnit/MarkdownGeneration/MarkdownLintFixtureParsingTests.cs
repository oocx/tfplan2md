using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Unit tests for the markdownlint-cli2 output parsing in <see cref="MarkdownLintFixture"/>.
/// The sample output was captured from a real <c>davidanson/markdownlint-cli2:v0.20.0</c> run.
/// Related feature: docs/features/162-net11-migration-cleanup/design.md (D3).
/// </summary>
public class MarkdownLintFixtureParsingTests
{
    /// <summary>
    /// Output of <c>markdownlint-cli2 -</c> for one input with two consecutive blank-line runs.
    /// markdownlint-cli2 writes the header and summary to stdout and the violations to stderr.
    /// </summary>
    private const string StdinOutput = """
        markdownlint-cli2 v0.20.0 (markdownlint v0.40.0)
        Finding:
        Linting: 1 file(s)
        Summary: 2 error(s)
        stdin:3 error MD012/no-multiple-blanks Multiple consecutive blank lines [Expected: 1; Actual: 2]
        stdin:4 error MD012/no-multiple-blanks Multiple consecutive blank lines [Expected: 1; Actual: 3]
        """;

    /// <summary>
    /// Output of <c>markdownlint-cli2 "*.md"</c> over a mounted directory with three files.
    /// </summary>
    private const string MultiFileOutput = """
        markdownlint-cli2 v0.20.0 (markdownlint v0.40.0)
        Finding: *.md
        Linting: 3 file(s)
        Summary: 4 error(s)
        broken.md:3 error MD012/no-multiple-blanks Multiple consecutive blank lines [Expected: 1; Actual: 2]
        broken.md:4 error MD012/no-multiple-blanks Multiple consecutive blank lines [Expected: 1; Actual: 3]
        other.md:1 error MD022/blanks-around-headings Headings should be surrounded by blank lines [Expected: 1; Actual: 0; Below] [Context: "# Other"]
        other.md:9:81 error MD013/line-length Line length [Expected: 80; Actual: 712]
        """;

    /// <summary>
    /// Output when markdownlint-cli2 finds nothing to lint (an empty or unreadable mount).
    /// </summary>
    private const string NoFilesOutput = """
        markdownlint-cli2 v0.20.0 (markdownlint v0.40.0)
        Finding: *.md
        Linting: 0 file(s)
        Summary: 0 error(s)
        """;

    /// <summary>
    /// Verifies a single stdin violation line yields its file, line, rule and message.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task ParseViolations_SingleStdinLine_ReturnsLineRuleAndMessage()
    {
        var violations = MarkdownLintFixture.ParseViolations(StdinOutput);

        await Assert.That(violations.Count).IsEqualTo(2);
        var first = violations[0];
        await Assert.That(first.File).IsEqualTo("stdin");
        await Assert.That(first.Line).IsEqualTo(3);
        await Assert.That(first.RuleId).IsEqualTo("MD012");
        await Assert.That(first.RuleName).IsEqualTo("no-multiple-blanks");
        await Assert.That(first.Message).IsEqualTo("Multiple consecutive blank lines [Expected: 1; Actual: 2]");
        await Assert.That(violations[1].Line).IsEqualTo(4);
    }

    /// <summary>
    /// Verifies that violations from several files are attributed to the right file,
    /// including lines that carry a column, and that header and summary lines are ignored.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task ParseViolations_MultiFileOutput_AttributesEachViolationToItsFile()
    {
        var violations = MarkdownLintFixture.ParseViolations(MultiFileOutput.Replace("\n", "\r\n", StringComparison.Ordinal));

        await Assert.That(violations.Count).IsEqualTo(4);
        await Assert.That(violations.Count(v => v.File == "broken.md")).IsEqualTo(2);
        await Assert.That(violations.Count(v => v.File == "other.md")).IsEqualTo(2);

        var withColumn = violations.Single(v => v.RuleId == "MD013");
        await Assert.That(withColumn.File).IsEqualTo("other.md");
        await Assert.That(withColumn.Line).IsEqualTo(9);
        await Assert.That(withColumn.RuleName).IsEqualTo("line-length");
        await Assert.That(withColumn.Message).IsEqualTo("Line length [Expected: 80; Actual: 712]");

        var heading = violations.Single(v => v.RuleId == "MD022");
        await Assert.That(heading.Message).EndsWith("[Context: \"# Other\"]");
    }

    /// <summary>
    /// Verifies that output containing only header and summary lines yields no violations.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task ParseViolations_NoViolationLines_ReturnsEmpty()
    {
        var violations = MarkdownLintFixture.ParseViolations(NoFilesOutput);

        await Assert.That(violations).IsEmpty();
    }

    /// <summary>
    /// Verifies the linted-file count is read from the summary, and is null when the line is missing.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task ParseLintedFileCount_SummaryOutput_ReturnsCount()
    {
        await Assert.That(MarkdownLintFixture.ParseLintedFileCount(MultiFileOutput)).IsEqualTo(3);
        await Assert.That(MarkdownLintFixture.ParseLintedFileCount(NoFilesOutput)).IsEqualTo(0);
        await Assert.That(MarkdownLintFixture.ParseLintedFileCount("Linting: 112 file(s)\r\n")).IsEqualTo(112);
        await Assert.That(MarkdownLintFixture.ParseLintedFileCount("unexpected output")).IsNull();
    }
}
