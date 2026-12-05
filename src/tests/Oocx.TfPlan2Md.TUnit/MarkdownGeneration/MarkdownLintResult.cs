using System.Globalization;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Represents the result of a markdownlint validation run on a single input.
/// </summary>
/// <param name="ExitCode">The exit code from markdownlint (0 = success).</param>
/// <param name="StdOut">The standard output from the linting process.</param>
/// <param name="StdErr">The standard error from the linting process.</param>
/// <param name="Violations">Parsed list of markdown violations found.</param>
/// <param name="LintedFileCount">The number of files markdownlint reports it linted, or null if not reported.</param>
public record MarkdownLintResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    IReadOnlyList<MarkdownLintViolation> Violations,
    int? LintedFileCount)
{
    /// <summary>
    /// Gets a value indicating whether the markdown was actually linted and passed all rules.
    /// </summary>
    /// <remarks>
    /// A run that lints no input exits with code 0, so the linted-file count must be 1 for the
    /// result to count as valid.
    /// </remarks>
    public bool IsValid => ExitCode == 0 && Violations.Count == 0 && LintedFileCount == 1;

    /// <summary>
    /// Describes why the result is not valid: the violations, or the raw output when no
    /// violation could be parsed (nothing linted, or an unrecognized output format).
    /// </summary>
    /// <returns>A multi-line description for a test failure message.</returns>
    public string DescribeFailure()
    {
        if (Violations.Count > 0)
        {
            return $"{Violations.Count} violations:\n" +
                string.Join("\n", Violations.Select(v => $"  Line {v.Line}: {v.RuleId} - {v.Message}"));
        }

        return $"exit code {ExitCode}, linted {LintedFileCount?.ToString(CultureInfo.InvariantCulture) ?? "unknown"} file(s), " +
            $"no violation parsed. Raw output:\n{StdOut}\n{StdErr}";
    }
}
