using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>Markdown snapshots of the plan data that Terraform 1.16 and 1.17 added.</summary>
public class Terraform117SnapshotTests
{
    /// <summary>Covers reasons, replacements that keep the old object, check results and the new action details.</summary>
    /// <param name="plan">The plan in <c>TestData/tf117</c>.</param>
    [Test]
    [Arguments("reasons")]
    [Arguments("leftovers")]
    [Arguments("checks")]
    [Arguments("failed-conditions")]
    [Arguments("actions-on-failure")]
    [Arguments("actions-invoke-calling-resource")]
    public void Markdown_MatchesSnapshot(string plan)
    {
        var markdown = Render(File.ReadAllText(Terraform117TestSupport.PlanPath(plan)), "--hide-metadata");

        SnapshotTestAssertions.AssertNoEmojiFollowedByRegularSpace(markdown, $"tf117-{plan}.md");
        SnapshotTestAssertions.AssertMatchesSnapshot($"tf117-{plan}.md", markdown);
    }
}
