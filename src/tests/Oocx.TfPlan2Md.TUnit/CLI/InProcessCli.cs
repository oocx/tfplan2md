using AwesomeAssertions;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Runs the complete command inside the test process. This is much cheaper than <see cref="CliProcess"/> and enough
/// when a test only needs the report: just the texts of framework errors depend on the <c>runtimeconfig.json</c>.
/// Related documentation: docs/testing-strategy.md (Complete Command and Reference Tests).
/// </summary>
internal static class InProcessCli
{
    /// <summary>
    /// Options of every report. A test that compares a report with the output of <see cref="CliProcess"/> passes them
    /// to the process too. The render target is GitHub, because the default target Azure DevOps also writes a pipeline
    /// variable to the console.
    /// </summary>
    internal static readonly IReadOnlyList<string> ReportOptions = ["--hide-metadata", "--render-target", "github"];

    /// <summary>
    /// Creates a report with <see cref="ReportOptions"/>. It is written to a file, because all tests in this process
    /// share the console, and some capture it. For the same reason, only use input that gives no warning or error.
    /// </summary>
    /// <param name="directory">The directory for the report.</param>
    /// <param name="arguments">The other command-line arguments.</param>
    /// <returns>The report, as the command writes it to a file.</returns>
    internal static string CreateReport(TemporaryDirectory directory, params string[] arguments)
    {
        var report = directory.PathOf($"{Guid.NewGuid():N}.md");

        ProgramEntry.RunOnWorkerThread([.. ReportOptions, "--output", report, .. arguments]).Should().Be(0);

        return File.ReadAllText(report);
    }
}
