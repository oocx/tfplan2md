using System.IO;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Snapshot (golden file) tests for drift noise reduction: parent-collection classification (🚩 and 🔁), likely
/// provider read-back (📖) and drift ignore rules (🔕). The plans are rendered the way the command line renders
/// them, with every provider registered, because classification needs the providers' parent-child relationships.
/// Related feature: docs/features/166-drift-noise-reduction/design.md (Test Plan, C10, I15, O3, O4).
/// </summary>
public class DriftNoiseReductionSnapshotTests
{
    /// <summary>
    /// The snapshot of the classification and read-back fixture.
    /// </summary>
    private const string NoiseReductionSnapshot = "drift-noise-reduction.md";

    /// <summary>
    /// The snapshot of the ignore rules fixture.
    /// </summary>
    private const string IgnoreSnapshot = "drift-ignore.md";

    /// <summary>
    /// Renders the classification and read-back fixture with command-line defaults.
    /// </summary>
    /// <returns>The rendered Markdown.</returns>
    internal static string RenderDriftNoiseReduction()
        => RenderWithCliDefaults(File.ReadAllText(Path.Combine("TestData", "drift-noise-reduction-plan.json")), "--hide-metadata").Markdown;

    /// <summary>
    /// Renders the ignore fixture with rules from both sources: the rules file and one <c>--drift-ignore</c> option.
    /// </summary>
    /// <returns>The rendered Markdown.</returns>
    internal static string RenderDriftIgnore()
        => RenderWithCliDefaults(
            File.ReadAllText(Path.Combine("TestData", "drift-ignore-plan.json")),
            "--hide-metadata",
            "--drift-ignore-file",
            Path.GetFullPath(Path.Combine("TestData", "DriftIgnore", "drift-ignore-rules.json")),
            "--drift-ignore",
            "*.etag").Markdown;

    /// <summary>O3: every relationship kind, every class and marker, and read-back on several resources.</summary>
    [Test]
    public void Snapshot_DriftNoiseReduction_MatchesBaseline()
    {
        var markdown = RenderDriftNoiseReduction();

        SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, NoiseReductionSnapshot);
        SnapshotTestAssertions.AssertMatchesSnapshot(NoiseReductionSnapshot, markdown);
    }

    /// <summary>C10: the report never asserts a cause or an intent for drift.</summary>
    [Test]
    public void Snapshot_DriftNoiseReduction_ContainsNoIntentWords()
    {
        var markdown = RenderDriftNoiseReduction();

        markdown.Should().Contain("🚩").And.Contain("🔁").And.Contain("📖");
        foreach (var word in new[] { "manual", "ClickOps", "out-of-band", "out of band" })
        {
            markdown.Should().NotContainEquivalentOf(word);
        }
    }

    /// <summary>O4: rules from a file and from the option, a <c>[*]</c> rule, and the 🔕 note.</summary>
    [Test]
    public void Snapshot_DriftIgnore_MatchesBaseline()
    {
        var markdown = RenderDriftIgnore();

        SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, IgnoreSnapshot);
        SnapshotTestAssertions.AssertMatchesSnapshot(IgnoreSnapshot, markdown);
    }

    /// <summary>I15: the <c>reason</c> of a rule is never rendered.</summary>
    [Test]
    public void Snapshot_DriftIgnore_DoesNotContainReasons()
    {
        var markdown = RenderDriftIgnore();

        markdown.Should().Contain("🔕").And.Contain("repository[*].branch_name");
        markdown.Should().NotContain("Repository size changes on every refresh")
            .And.NotContain("trims the refs/heads/ prefix")
            .And.NotContain("drift-ignore-rules.json");
    }
}
