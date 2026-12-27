using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests how the report shows review notes, with a source made for the test. The tests of each view check its own notes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Rules for all views, Review notes).
/// </summary>
public class HtmlReviewNoteTests
{
    [Test]
    public void Notes_AreCountedInTheVerdict_AndShownInTheCards()
    {
        var html = Render(new HtmlViewOptions(), address => address == "test_net.b" ? 2 : 1);

        var verdict = InsightPlans.SectionText(html, "verdict");
        verdict.Should().Contain("Review before applying").And.Contain("🔎 3 review notes: test_net.a, test_net.b");
        html.Should().Contain("<a href=\"#r-test_net-b\"").And.Contain("data-verdict=\"attention\"");
        HtmlTestSupport.ResourceTextByAddress(html)["test_net.b"].Should().Contain("Note 1 about &lt;b&gt;").And.Contain("Note 2 about &lt;b&gt;");
    }

    [Test]
    public void OneNote_IsSingular() => InsightPlans.SectionText(Render(new HtmlViewOptions(), address => address == "test_net.b" ? 1 : 0), "verdict").Should().Contain("🔎 1 review note: test_net.b");

    [Test]
    [Arguments(10, false)]
    [Arguments(11, true)]
    public void NotesOnManyResources_FoldAfterTen(int resources, bool folds)
    {
        var changes = Enumerable.Range(0, resources).Select(index => InsightPlans.Change($"azurerm_virtual_network.n{index:d2}", "update", Network("10.0.0.0/8"), Network("10.0.0.0/16")));

        var html = InsightPlans.Render(changes);
        var verdict = InsightPlans.SectionText(html, "verdict");

        verdict.Should().Contain($"🔎 {resources} review notes: azurerm_virtual_network.n00, ").And.Contain($"azurerm_virtual_network.n{resources - 1:d2}");
        verdict.Contains("Show 1 more", StringComparison.Ordinal).Should().Be(folds);
        html.Split("aria-label=\"Preview of azurerm_virtual_network").Length.Should().Be(11, because: "only the links before the fold have previews");

        static string Network(string space) => $"{{\"name\": \"n\", \"address_space\": [\"{space}\"], \"subnet\": [{{\"name\": \"s\", \"address_prefixes\": [\"10.1.0.0/24\"]}}]}}";
    }

    [Test]
    public void ViewThatIsOff_AddsNoNotes()
    {
        var html = Render(new HtmlViewOptions { ChangeMap = false }, _ => 1);

        html.Should().NotContain("review note").And.NotContain("Note 1").And.Contain("data-verdict=\"clear\"");
    }

    /// <summary>
    /// Renders two resources with notes that belong to the change map.
    /// </summary>
    private static string Render(HtmlViewOptions options, Func<string, int> notes)
    {
        var plan = new System.Text.Json.Nodes.JsonObject
        {
            ["format_version"] = "1.2",
            ["terraform_version"] = "1.14.0",
            ["resource_changes"] = new System.Text.Json.Nodes.JsonArray(
                InsightPlans.Change("test_net.a", "update", "{\"x\": 1}", "{\"x\": 2}"),
                InsightPlans.Change("test_net.b", "update", "{\"x\": 1}", "{\"x\": 2}")),
        };
        var model = HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan.ToJsonString()), mappingPath: null).Model;
        var source = new ReviewNoteSource(
            views => views.ChangeMap,
            report => report.PlanResources.SelectMany(resource => Enumerable.Range(1, notes(resource.Address))
                .Select(number => new ReviewNote(resource, [DisplayPart.Plain($"Note {number} about "), DisplayPart.Code("<b>")]))));
        return new HtmlReportRenderer(insights: HtmlInsights.Create(options, [], [], [source], [])).Render(model);
    }
}
