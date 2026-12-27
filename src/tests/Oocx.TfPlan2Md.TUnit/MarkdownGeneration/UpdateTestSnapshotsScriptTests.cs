using System.Text.RegularExpressions;
using TUnit.Assertions;
using TUnit.Assertions.Extensions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Guards <c>scripts/update-test-snapshots.sh</c> against the hard-coded values that made it
/// silently regenerate nothing after the .NET 11 upgrade.
/// Related feature: docs/features/162-net11-migration-cleanup/design.md (D4).
/// </summary>
public class UpdateTestSnapshotsScriptTests
{
    /// <summary>
    /// Verifies the script lists no snapshot test classes and names no target framework,
    /// and discovers the classes from the test code instead.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous unit test.</returns>
    [Test]
    public async Task UpdateTestSnapshotsScript_Content_HasNoClassListOrTargetFramework()
    {
        // Tests run from bin/<Configuration>/<TargetFramework>/, so we need to go up to the repo root
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
        var script = await File.ReadAllTextAsync(Path.Combine(repoRoot, "scripts", "update-test-snapshots.sh"));

        var targetFramework = Regex.Match(script, @"net[0-9]+\.[0-9]", RegexOptions.None, TimeSpan.FromSeconds(1.5));

        await Assert.That(targetFramework.Success).IsFalse();
        await Assert.That(script).DoesNotContain("SNAPSHOT_TEST_CLASSES");
        await Assert.That(script).Contains("SnapshotTestAssertions.AssertMatchesSnapshot");
    }
}
