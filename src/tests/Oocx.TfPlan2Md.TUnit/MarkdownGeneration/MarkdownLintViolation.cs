namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Represents a single markdownlint violation.
/// </summary>
/// <param name="File">The linted file name, or <c>stdin</c> for input passed on standard input.</param>
/// <param name="Line">The line number where the violation occurred.</param>
/// <param name="RuleId">The rule ID (e.g., "MD012").</param>
/// <param name="RuleName">The rule name (e.g., "no-multiple-blanks").</param>
/// <param name="Message">The detailed violation message.</param>
public record MarkdownLintViolation(
    string File,
    int Line,
    string RuleId,
    string RuleName,
    string Message);
