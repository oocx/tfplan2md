using System.Globalization;
using System.Text.RegularExpressions;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Parses markdownlint-cli2 output for <see cref="MarkdownLintFixture"/>, and guards the batch file
/// names so that every violation in that output can be attributed back to its file.
/// </summary>
internal static class MarkdownLintOutputParser
{
    /// <summary>
    /// Matches one violation line: <c>&lt;file&gt;:&lt;line&gt;[:&lt;column&gt;] [error |warning ]&lt;RULE&gt;/&lt;names&gt; &lt;message&gt;</c>.
    /// The file is <c>stdin</c> for input passed on standard input.
    /// </summary>
    private static readonly Regex ViolationPattern = new(
        @"^(?<file>[^\s:]+):(?<line>\d+)(?::\d+)?\s+(?:(?:error|warning)\s+)?(?<rule>MD\d+)/(?<names>\S+)\s+(?<message>.+)$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1.5));

    /// <summary>
    /// Matches the <c>Linting: N file(s)</c> summary line.
    /// </summary>
    private static readonly Regex LintedFileCountPattern = new(
        @"^Linting:\s+(?<count>\d+)\s+file\(s\)",
        RegexOptions.CultureInvariant | RegexOptions.Multiline,
        TimeSpan.FromSeconds(1.5));

    /// <summary>
    /// Matches the <c>Summary: N error(s)</c> summary line.
    /// </summary>
    private static readonly Regex ErrorCountPattern = new(
        @"^Summary:\s+(?<count>\d+)\s+error\(s\)",
        RegexOptions.CultureInvariant | RegexOptions.Multiline,
        TimeSpan.FromSeconds(1.5));

    /// <summary>
    /// Ensures a batch file name can be linted and its violations attributed back to it.
    /// </summary>
    /// <param name="fileName">The file name to check.</param>
    /// <exception cref="ArgumentException">
    /// The name is not a plain file name ending in <c>.md</c>, starts with a dot (skipped by the
    /// <c>*.md</c> glob), or contains whitespace or a colon (not matched by the violation parser).
    /// </exception>
    internal static void ValidateFileName(string fileName)
    {
        if (!fileName.EndsWith(".md", StringComparison.Ordinal)
            || Path.GetFileName(fileName) != fileName
            || fileName.StartsWith('.')
            || fileName.Any(c => c == ':' || char.IsWhiteSpace(c)))
        {
            throw new ArgumentException(
                $"'{fileName}' must be a plain file name ending in .md, without a leading dot, whitespace or colons.",
                nameof(fileName));
        }
    }

    /// <summary>
    /// Parses markdownlint-cli2 output into individual violations.
    /// </summary>
    /// <param name="output">The raw output (stdout and stderr) from markdownlint-cli2.</param>
    /// <returns>The violations, in output order. Header and summary lines are ignored.</returns>
    internal static List<MarkdownLintViolation> ParseViolations(string output)
    {
        var violations = new List<MarkdownLintViolation>();

        foreach (var rawLine in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            // Example: broken.md:3 error MD012/no-multiple-blanks Multiple consecutive blank lines [Expected: 1; Actual: 2]
            var match = ViolationPattern.Match(rawLine.TrimEnd('\r'));
            if (!match.Success)
            {
                continue;
            }

            violations.Add(new MarkdownLintViolation(
                match.Groups["file"].Value,
                int.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture),
                match.Groups["rule"].Value,
                match.Groups["names"].Value,
                match.Groups["message"].Value));
        }

        return violations;
    }

    /// <summary>
    /// Reads the number of linted files from the <c>Linting: N file(s)</c> summary line.
    /// </summary>
    /// <param name="output">The raw output from markdownlint-cli2.</param>
    /// <returns>The linted-file count, or <see langword="null"/> when the line is missing.</returns>
    internal static int? ParseLintedFileCount(string output)
    {
        var match = LintedFileCountPattern.Match(output);
        return match.Success
            ? int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>
    /// Reads the total number of reported violations from the <c>Summary: N error(s)</c> line, so a
    /// caller can detect violation lines the parser failed to recognize.
    /// </summary>
    /// <param name="output">The raw output from markdownlint-cli2.</param>
    /// <returns>The error count, or <see langword="null"/> when the line is missing.</returns>
    internal static int? ParseErrorCount(string output)
    {
        var match = ErrorCountPattern.Match(output);
        return match.Success
            ? int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture)
            : null;
    }
}
