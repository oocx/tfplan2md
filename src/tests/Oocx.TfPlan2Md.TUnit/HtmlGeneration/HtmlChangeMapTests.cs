using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the change map: from how many resources it shows, that its squares match the summary, and their order.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 1).
/// </summary>
public partial class HtmlChangeMapTests
{
    [Test]
    [Arguments(49, false)]
    [Arguments(50, true)]
    public void Map_ShowsFromFiftyResources(int count, bool expected)
    {
        var html = InsightPlans.Render(Enumerable.Range(0, count).Select(index => Resource("azurerm_resource_group.r" + index, "create")));

        html.Contains("id=\"change-map-heading\"", StringComparison.Ordinal).Should().Be(expected);
        SquareRegex().Count(html).Should().Be(expected ? count : 0);
    }

    [Test]
    public void Map_HasOneSquarePerCard_InTheOrderOfTheRisk()
    {
        var html = InsightPlans.RenderShop();

        var targets = SquareRegex().Matches(html).Select(match => match.Groups[1].Value).ToList();
        var cards = CardRegex().Matches(html).Select(match => match.Groups[1].Value).ToList();
        targets.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(cards);
        string.Join(' ', ActionRegex().Matches(Map(html)).Select(match => match.Groups[1].Value))
            .Should().Be("delete update create delete replace update create update create delete replace update create", because: "each module lists its highest risk first");
    }

    [Test]
    public void Map_CountsPerActionMatchTheSummary()
    {
        var html = InsightPlans.RenderShop();
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var action = string.Empty;
        foreach (var opened in ActionOrSquareRegex().Matches(Map(html)).Select(match => match.Groups[1]))
        {
            if (opened.Success)
            {
                action = opened.Value;
            }
            else
            {
                counts[action] = counts.GetValueOrDefault(action) + 1;
            }
        }

        counts.Should().Equal(new Dictionary<string, int> { ["delete"] = 3, ["update"] = 25, ["create"] = 22, ["replace"] = 7 });
        html.Should().Contain("Replaced or destroyed (10)").And.Contain("With findings (3)");
    }

    [Test]
    public void Map_IsTheLastPartOfTheSummary_AndLeavesOutTheFindingsWithoutAny()
    {
        var html = InsightPlans.Render(Enumerable.Range(0, 60).Select(index => Resource($"module.m{index % 3}.azurerm_resource_group.r{index}", "create")));

        html.Should().Contain("Changes by action").And.NotContain("With findings").And.NotContain("A dot marks");
        html.IndexOf("change-map-heading", StringComparison.Ordinal).Should().BeGreaterThan(html.IndexOf("Changes by action", StringComparison.Ordinal));
        Regex.Count(Map(html), "data-module=\"module\\.m[012]\\.\"").Should().Be(3);
    }

    /// <summary>
    /// Builds a resource group change.
    /// </summary>
    private static JsonObject Resource(string address, string action)
        => InsightPlans.Change(address, action, null, """{"name":"rg","location":"westeurope"}""");

    /// <summary>
    /// Cuts the map out of a report.
    /// </summary>
    private static string Map(string html)
    {
        var start = html.IndexOf("class=\"change-map\"", StringComparison.Ordinal);
        return html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
    }

    [GeneratedRegex("<a href=\"#(r-[^\"]+)\"[^>]*><i>", RegexOptions.None, 1000)]
    private static partial Regex SquareRegex();

    [GeneratedRegex("<article class=\"resource\" id=\"([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex CardRegex();

    [GeneratedRegex("<div data-action=\"([^\"]+)\"", RegexOptions.None, 1000)]
    private static partial Regex ActionRegex();

    [GeneratedRegex("<div data-action=\"([^\"]+)\"|<i>", RegexOptions.None, 1000)]
    private static partial Regex ActionOrSquareRegex();
}
