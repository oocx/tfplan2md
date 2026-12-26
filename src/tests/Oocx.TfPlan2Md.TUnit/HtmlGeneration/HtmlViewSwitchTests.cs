using System.Text;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the switches of the views in the rendered report: every view works as the only one, and the markdown report
/// never changes.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (Feature flags, All views).
/// </summary>
public partial class HtmlViewSwitchTests
{
    /// <summary>Gets a part of the report that only the named view writes.</summary>
    private static readonly Dictionary<string, string> Marks = new()
    {
        ["change-map"] = "id=\"change-map-heading\"",
        ["same-changes"] = "id=\"sc-0\"",
        ["replacement-causes"] = "id=\"rc-0\"",
        ["resource-previews"] = "id=\"rp-0\"",
        ["value-explanations"] = "id=\"ex-0\"",
    };

    [Test]
    public void AllOff_WritesNoneOfTheViews()
    {
        var html = InsightPlans.RenderShop(InsightPlans.AllOff) + InsightPlans.RenderFile(InsightPlans.GroupsPlanPath, InsightPlans.AllOff);

        Marks.Values.Should().OnlyContain(mark => !html.Contains(mark, StringComparison.Ordinal));
        html.Should().NotContain(" data-same").And.NotContain("id=\"fs\"");
    }

    [Test]
    [Arguments("change-map", false)]
    [Arguments("same-changes", true)]
    [Arguments("replacement-causes", true)]
    [Arguments("resource-previews", false)]
    [Arguments("value-explanations", false)]
    public void EachView_WorksAsTheOnlyOne(string name, bool groupsPlan)
    {
        string[] options = [.. InsightPlans.AllOff, "--html-" + name];
        var html = groupsPlan ? InsightPlans.RenderFile(InsightPlans.GroupsPlanPath, options) : InsightPlans.RenderShop(options);

        Marks.Should().OnlyContain(mark => html.Contains(mark.Value, StringComparison.Ordinal) == (mark.Key == name));
        LinkProblems(html).Should().BeEmpty();
    }

    /// <summary>
    /// Checks the plans made for the HTML views. The invariant tests check that every plan shows all its values with the
    /// views on; rendering every plan twice more would take over a minute with code coverage.
    /// </summary>
    [Test]
    public void HtmlTestPlans_NoViewLosesACopyableValue()
    {
        var failures = new List<string>();
        foreach (var path in Directory.GetFiles(Path.Combine("TestData", "Html"), "*-plan.json"))
        {
            var plan = new TerraformPlanParser().Parse(File.ReadAllText(path));
            var on = HtmlTestSupport.Render(plan, mappingPath: null).Html;
            var off = HtmlTestSupport.Render(plan, mappingPath: null, InsightPlans.AllOff).Html;
            failures.AddRange(Copyable(off).Except(Copyable(on)).Select(value => $"{Path.GetFileName(path)}: '{value}' is lost"));
        }

        string.Join('\n', failures).Should().BeEmpty();
    }

    [Test]
    public void Markdown_IsTheSame_WithAndWithoutTheViews()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(InsightPlans.ShopPlanPath));

        var on = HtmlTestSupport.RenderBoth(plan, "--hide-metadata").Markdown;
        var off = HtmlTestSupport.RenderBoth(plan, ["--hide-metadata", .. InsightPlans.AllOff]).Markdown;

        on.Should().Be(off);
    }

    [Test]
    public void LargePlan_EachViewStaysSmall()
    {
        const int Resources = 100;
        var plan = new TerraformPlanParser().Parse(HtmlOutputSizeTests.LargePlan(Resources));
        int BytesPerResource(string view, int none) => (Size([.. InsightPlans.AllOff, "--html-" + view]) - none) / Resources;
        int Size(params string[] args) => Encoding.UTF8.GetByteCount(HtmlTestSupport.Render(plan, mappingPath: null, args).Html);

        var none = Size(InsightPlans.AllOff);

        // Seven more views follow within 4 MB for 1,000 resources, so these guards sit about a tenth above the sizes measured
        // on 2026-12-26: 104 and 102 bytes. With 1,000 resources they take 73 and 98, because larger groups share more.
        BytesPerResource("change-map", none).Should().BeInRange(1, 114);
        BytesPerResource("value-explanations", none).Should().BeInRange(1, 112);
        BytesPerResource("resource-previews", none).Should().Be(0, because: "no resource of this plan links to another");
    }

    /// <summary>
    /// Guards the bytes that the two views of groups add, measured on 2026-12-26 with 100 resources and about a tenth of room.
    /// </summary>
    [Test]
    public void ManyEqualChangesAndReplacements_EachViewStaysSmall()
    {
        const int Resources = 100;
        var equal = Enumerable.Range(0, Resources).Select(index => InsightPlans.Change($"test_thing.t{index}", "update", "{\"tls\": \"1.0\"}", "{\"tls\": \"1.2\"}"));
        var replaced = Enumerable.Range(0, Resources).Select(index => InsightPlans.Change(
            $"test_app.a{index}", "replace", "{\"net_id\": \"1\"}", "{}", "{\"net_id\": true}", replacePaths: "[[\"net_id\"]]"));
        var source = InsightPlans.Change("test_net.a", "replace", "{\"id\": \"1\", \"name\": \"o\"}", "{\"name\": \"n\"}", "{\"id\": true}", replacePaths: "[[\"name\"]]");
        var references = Enumerable.Range(0, Resources).Select(index => ($"test_app.a{index}", "net_id", "test_net.a.id")).ToArray();
        var changes = equal.Concat(replaced).Append(source).ToList();
        int Size(params string[] args) => Encoding.UTF8.GetByteCount(InsightPlans.RenderWithReferences(changes.Select(change => change.DeepClone().AsObject()), references, args));

        var none = Size(InsightPlans.AllOff);

        ((Size([.. InsightPlans.AllOff, "--html-same-changes"]) - none) / Resources).Should().BeInRange(1, 190);
        ((Size([.. InsightPlans.AllOff, "--html-replacement-causes"]) - none) / Resources).Should().BeInRange(1, 510);
    }

    /// <summary>
    /// Returns the values with a copy button.
    /// </summary>
    private static HashSet<string> Copyable(string html) => CopyRegex().Matches(html).Select(match => match.Groups[1].Value).ToHashSet();

    /// <summary>
    /// Returns the targets of links and popover invokers that do not exist.
    /// </summary>
    private static List<string> LinkProblems(string html)
    {
        var ids = IdRegex().Matches(html).Select(match => match.Groups[1].Value).ToList();
        ids.Should().OnlyHaveUniqueItems();
        return TargetRegex().Matches(html).Select(match => match.Groups[1].Value).Except(ids).ToList();
    }

    [GeneratedRegex(" data-copy[^>]*>([^<]*)<", RegexOptions.None, 1000)]
    private static partial Regex CopyRegex();

    [GeneratedRegex(" id=\"([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex IdRegex();

    [GeneratedRegex(" (?:interestfor=\"|popovertarget=\"|href=\"#)([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex TargetRegex();
}
