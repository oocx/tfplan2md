using AwesomeAssertions;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Keeps the report current that <c>scripts/verify-release-binary.sh</c> compares every release binary with.
/// Related feature: docs/features/170-reduce-binary-size/design.md (Checking every release binary before upload).
/// </summary>
public class CliComprehensiveDemoSnapshotTests
{
    /// <summary>The options equal the ones in the script.</summary>
    [Test]
    [ParallelLimiter<CliProcessLimit>]
    [Timeout(CliProcessLimit.TestTimeout)]
    public async Task Run_ComprehensiveDemo_MatchesSnapshot(CancellationToken cancellationToken)
    {
        using var directory = new TemporaryDirectory();
        var report = directory.PathOf("report.md");

        var result = await CliProcess.RunAsync(
            ["--hide-metadata", "--principal-mapping", DemoPaths.DemoPrincipalsPath, "--output", report, DemoPaths.DemoPlanPath],
            null,
            cancellationToken);

        result.StandardError.Should().BeEmpty();
        result.ExitCode.Should().Be(0);
        SnapshotTestAssertions.AssertMatchesSnapshot("cli-comprehensive-demo.md", await File.ReadAllTextAsync(report, cancellationToken));
    }
}
