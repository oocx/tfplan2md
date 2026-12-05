namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Represents the result of one markdownlint run over several files.
/// </summary>
/// <param name="ExitCode">The exit code from markdownlint (0 = success).</param>
/// <param name="StdOut">The standard output from the linting process.</param>
/// <param name="StdErr">The standard error from the linting process.</param>
/// <param name="ViolationsByFile">The parsed violations, keyed by the linted file name. Files without violations are absent.</param>
/// <param name="LintedFileCount">The number of files markdownlint reports it linted, or null if not reported.</param>
public record MarkdownLintBatchResult(
    int ExitCode,
    string StdOut,
    string StdErr,
    IReadOnlyDictionary<string, IReadOnlyList<MarkdownLintViolation>> ViolationsByFile,
    int? LintedFileCount);
