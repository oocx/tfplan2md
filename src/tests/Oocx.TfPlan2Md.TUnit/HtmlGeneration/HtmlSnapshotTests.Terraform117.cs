using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using Oocx.TfPlan2Md.Tests.Terraform117;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>Snapshots of the plan data that Terraform 1.16 and 1.17 added.</summary>
public partial class HtmlSnapshotTests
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
    public void Terraform117_MatchesSnapshot(string plan)
        => SnapshotTestAssertions.AssertMatchesSnapshot($"html/tf117-{plan}.html", Render(Terraform117TestSupport.PlanPath(plan), mappingPath: null));
}
