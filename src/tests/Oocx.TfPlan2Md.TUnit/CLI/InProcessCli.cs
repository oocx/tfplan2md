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
    /// Creates a report without metadata. It is written to a file, because the console is shared by all tests that
    /// run in parallel.
    /// </summary>
    /// <param name="directory">The directory for the report.</param>
    /// <param name="arguments">The other command-line arguments.</param>
    /// <returns>The report, as the command writes it to a file.</returns>
    internal static string CreateReport(TemporaryDirectory directory, params string[] arguments)
    {
        var report = directory.PathOf($"{Guid.NewGuid():N}.md");

        ProgramEntry.RunOnWorkerThread(["--hide-metadata", "--output", report, .. arguments]).Should().Be(0);

        return File.ReadAllText(report);
    }
}
