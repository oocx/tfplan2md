using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the verdict line of a plan with no resource changes: it names what does change, outputs or actions, and says
/// "No changes" only when nothing does.
/// Related feature: docs/features/171-html-output/specification.md (§2.4, verdict).
/// </summary>
public class HtmlVerdictTests
{
    [Test]
    public void InvokeOnlyPlan_SaysOnlyActionsRun()
        => Verdict(File.ReadAllText(Path.Combine("TestData", "tf114", "actions-invoke-only-plan.json")))
            .Should().Be("No resource changes; only actions run.");

    [Test]
    public void ChangedRootOutput_SaysOnlyOutputsChange()
        => Verdict(PlanWithOutput("update", "\"old\"", "\"new\"")).Should().Be("No resource changes; only outputs change.");

    [Test]
    public void UnchangedRootOutput_SaysNoChanges()
        => Verdict(PlanWithOutput("no-op", "\"same\"", "\"same\"")).Should().Be("No changes.");

    private static string Verdict(string planJson)
    {
        var (_, html) = HtmlTestSupport.Render(new TerraformPlanParser().Parse(planJson), mappingPath: null);
        var start = html.IndexOf("data-verdict=\"clear\"><p>", StringComparison.Ordinal);
        start.Should().BeGreaterThan(-1, because: "a plan without resource changes has a clear verdict");
        start += "data-verdict=\"clear\"><p>".Length;
        return html[start..html.IndexOf("</p>", start, StringComparison.Ordinal)].Replace("✅\u00A0", string.Empty, StringComparison.Ordinal);
    }

    private static string PlanWithOutput(string action, string before, string after) => $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [],
          "output_changes": {
            "endpoint": {
              "actions": ["{{action}}"],
              "before": {{before}},
              "after": {{after}},
              "after_unknown": false,
              "before_sensitive": false,
              "after_sensitive": false
            }
          }
        }
        """;
}
