using AwesomeAssertions;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.HtmlGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.CLI;

/// <summary>
/// Tests the options that switch single views of the HTML report on and off.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Feature flags).
/// </summary>
public class HtmlViewOptionTests
{
    /// <summary>The plan argument; parsing never opens it.</summary>
    private const string Plan = "plan.json";

    /// <summary>Gets the option names with the state of their view.</summary>
    private static readonly Dictionary<string, Func<HtmlViewOptions, bool>> Views = new()
    {
        ["change-map"] = views => views.ChangeMap,
        ["same-changes"] = views => views.SameChanges,
        ["replacement-causes"] = views => views.ReplacementCauses,
        ["network-map"] = views => views.NetworkMap,
        ["traffic-matrix"] = views => views.TrafficMatrix,
        ["access-tree"] = views => views.AccessTree,
        ["conditional-access-flow"] = views => views.ConditionalAccessFlow,
        ["lifecycle-timeline"] = views => views.LifecycleTimeline,
        ["resource-previews"] = views => views.ResourcePreviews,
        ["value-explanations"] = views => views.ValueExplanations,
    };

    [Test]
    public void WithoutOptions_EveryViewIsOn()
    {
        var options = CliParser.Parse([Plan, "--format", "html"]).HtmlViews;

        Views.Values.Should().OnlyContain(isOn => isOn(options));
    }

    [Test]
    [MatrixDataSource]
    public void EachView_SwitchesOnItsOwn_WithBothFormsAndBothOutputs(
        [Matrix("change-map", "same-changes", "replacement-causes", "network-map", "traffic-matrix", "access-tree", "conditional-access-flow", "lifecycle-timeline", "resource-previews", "value-explanations")] string name,
        [Matrix("--format=html", "--html-output=r.html")] string output)
    {
        var outputArgs = output.Split('=');

        var off = CliParser.Parse([Plan, .. outputArgs, "--no-html-" + name]).HtmlViews;
        var lastOff = CliParser.Parse([Plan, .. outputArgs, "--html-" + name, "--no-html-" + name]).HtmlViews;
        var lastOn = CliParser.Parse([Plan, "--no-html-" + name, .. outputArgs, "--html-" + name]).HtmlViews;

        Views.Should().OnlyContain(view => view.Value(off) == (view.Key != name), because: "only the named view is off");
        lastOff.Should().Be(off, because: "the last form wins");
        lastOn.Should().Be(new HtmlViewOptions(), because: "the last form wins");
    }

    [Test]
    [MatrixDataSource]
    public void RunWithoutHtmlOutput_RejectsTheOption_BeforeItReadsThePlan(
        [Matrix("--html-", "--no-html-")] string form,
        [Matrix("change-map", "same-changes", "replacement-causes", "network-map", "traffic-matrix", "access-tree", "conditional-access-flow", "lifecycle-timeline", "resource-previews", "value-explanations")] string name)
    {
        // Parsing opens no file, and the plan does not exist.
        var parse = () => CliParser.Parse(["does-not-exist.json", form + name, "-o", "report.md"]);

        parse.Should().Throw<CliParseException>().WithMessage($"{form}{name} needs HTML output. Add --format html or --html-output.");
    }

    [Test]
    public void SeveralRejectedOptions_NameTheFirst()
    {
        var parse = () => CliParser.Parse([Plan, "--no-html-change-map", "--html-value-explanations"]);

        parse.Should().Throw<CliParseException>().WithMessage("--no-html-change-map needs HTML output*");
    }

    [Test]
    [Arguments("--html-change-maps")]
    [Arguments("--no-html-")]
    [Arguments("--no-html-output")]
    [Arguments("--html-Change-Map")]
    public void MisspelledOption_IsUnknown(string option)
    {
        var parse = () => CliParser.Parse([Plan, "--format", "html", option]);

        parse.Should().Throw<CliParseException>().WithMessage("Unknown option: " + option);
    }

    [Test]
    public void Help_ListsEveryViewInItsOwnGroup()
    {
        var help = HelpTextProvider.GetHelpText();

        var group = help[help.IndexOf("Views of the HTML report", StringComparison.Ordinal)..];
        foreach (var name in Views.Keys)
        {
            group.Should().Contain("--html-" + name);
        }

        group.Should().Contain("--no-html-<name>");
    }
}
