using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Reporting.SameChanges;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests which resources count as equal, what the group and its cards say, and that hidden values have no influence.
/// Related feature: docs/features/171-html-output/specification-html-insights.md (view 2).
/// </summary>
public class HtmlSameChangeTests
{
    /// <summary>The class of the section.</summary>
    private const string Section = "same-changes";

    /// <summary>The changed attribute that all resources of the small plans share.</summary>
    private const string Tls = "\"tls\": \"1.0\"";

    [Test]
    public void Group_ListsTheCommonChangeOnce_AndTheDifferencesBeforeTheNames()
    {
        var text = InsightPlans.SectionText(InsightPlans.RenderFile(InsightPlans.GroupsPlanPath), Section);

        text.Split('\n').Should().ContainInOrder(
            "🔄 Change azurerm_storage_account 41 resources — in 4 modules",
            "⚠️ 4 differ",
            "37 change in exactly this way",
            "min_tls_version | TLS1_0 | TLS1_2",
            "⚠️ 4 also change something else",
            "main[3] in module.billing — 🆔 stbillweu04 in 📁 rg-billing 🌍 westeurope",
            "shared_access_key_enabled | ❌ false | ✅ true",
            "main[4] in module.logs — 🆔 stlogsweu05 in 📁 rg-logs 🌍 westeurope",
            "primary_access_key | (sensitive) | (sensitive)",
            "Show the 37 resources",
            "🔄 Change azurerm_servicebus_queue 6 resources — in one module",
            "default_message_ttl | P90D | P14D",
            "Show the 6 resources");
    }

    /// <summary>Resources that form a group of their own still differ from a group with a part of their changes.</summary>
    [Test]
    public void GroupWithMoreChanges_IsListedInTheOneWithAPartOfThem()
    {
        var html = Render(Many(6, _ => Tls, _ => "\"tls\": \"1.2\"").Concat(Many(5, _ => $"{Tls}, \"days\": 7", _ => "\"tls\": \"1.2\", \"days\": 14", "more")));

        InsightPlans.SectionText(html, Section).Split('\n').Should().ContainInOrder(
            "🔄 Change test_thing 11 resources — in one module", "⚠️ 5 differ", "6 change in exactly this way",
            "⚠️ 5 also change something else", "5 resources that change in the same way", "days | 7 | 14", "Show the 6 resources",
            "🔄 Change test_thing 5 resources — in one module", "5 change in exactly this way");
        HtmlTestSupport.ResourceTextByAddress(html)["test_thing.more0"].Should().Contain("Same change as 4 others");
    }

    [Test]
    public void ThirtyEightEqualAndThreeDifferent_FormOneGroup_AndEveryResourceKeepsItsCard()
    {
        var plan = Many(38, _ => Tls, _ => "\"tls\": \"1.2\"").Concat(Many(3, index => $"{Tls}, \"a{index}\": 1", index => $"\"tls\": \"1.2\", \"a{index}\": 2", "odd"));

        var html = Render(plan);

        InsightPlans.SectionText(html, Section).Split('\n').Should().ContainInOrder(
            "🔄 Change test_thing 41 resources — in one module", "⚠️ 3 differ", "38 change in exactly this way",
            "odd0", "a0 | 1 | 2", "odd1", "a1 | 1 | 2", "odd2", "a2 | 1 | 2", "Show the 38 resources");
        html.Should().NotContain("id=\"sc-1\"");
        HtmlTestSupport.ResourceTextByAddress(html).Should().HaveCount(41);
    }

    [Test]
    public void Cards_StayInTheirModules_AndNameTheirGroup()
    {
        var cards = HtmlTestSupport.ResourceTextByAddress(InsightPlans.RenderFile(InsightPlans.GroupsPlanPath));

        cards.Values.Count(text => text.Contains("Same change as 36 others", StringComparison.Ordinal)).Should().Be(37);
        cards.Values.Count(text => text.Contains("Same change as 5 others", StringComparison.Ordinal)).Should().Be(6);
        cards.Values.Count(text => text.Contains("Differs from its group: 37 resources", StringComparison.Ordinal)).Should().Be(4);
        cards["module.billing.azurerm_storage_account.main[3]"].Should().Contain("differs from its group").And.Contain("min_tls_version");
    }

    [Test]
    public void Filter_CountsTheEqualResources_AndMarksThemEverywhere()
    {
        var html = InsightPlans.RenderFile(InsightPlans.GroupsPlanPath);

        InsightPlans.Text(html).Should().Contain("Hide resources with the same change (43)");
        html.Split(" data-same").Should().HaveCount((43 * 4) + 1, because: "card, navigator, count and change map follow the filter");
    }

    [Test]
    [Arguments(SameChangeGroups.MinResources, true)]
    [Arguments(SameChangeGroups.MinResources - 1, false)]
    public void Section_NeedsFiveEqualResources(int count, bool isShown)
        => Render(Many(count, _ => Tls, _ => "\"tls\": \"1.2\"")).Contains("id=\"sc-0\"", StringComparison.Ordinal).Should().Be(isShown);

    [Test]
    [Arguments("{\"id\": \"1\"}", "{\"id\": \"1\"}", "{\"name\": true}")]
    [Arguments("{\"name\": \"a\"}", "{\"name\": \"b\"}", "{}")]
    public void UnknownAndSensitiveChanges_FormNoGroup(string before, string after, string unknown)
    {
        var marks = unknown == "{}" ? "{\"name\": true}" : "{}";
        var html = InsightPlans.Render(Enumerable.Range(0, 6).Select(index => InsightPlans.Change($"test_thing.t{index}", "update", before, after, unknown, marks, marks)));

        html.Should().NotContain("id=\"sc-0\"");
    }

    /// <summary>One side is visible: it stays visible, and the resource still never counts as equal.</summary>
    [Test]
    [Arguments("{\"key\": true}", "{}", "key | (sensitive) | new")]
    [Arguments("{}", "{\"key\": true}", "key | old | (sensitive)")]
    public void ValueWithOneSensitiveSide_IsADifference_AndKeepsTheVisibleSide(string beforeSensitive, string afterSensitive, string row)
    {
        var plan = Many(5, _ => Tls, _ => "\"tls\": \"1.2\"").Append(InsightPlans.Change(
            "test_thing.odd", "update", $"{{{Tls}, \"key\": \"old\"}}", "{\"tls\": \"1.2\", \"key\": \"new\"}", "{}", beforeSensitive, afterSensitive));

        InsightPlans.SectionText(Render(plan), Section).Split('\n').Should().ContainInOrder("⚠️ 1 also changes something else", "odd", row);
    }

    /// <summary>
    /// Three plans that differ only in hidden values: the same change, a change per resource, and hidden text that looks
    /// like the visible one. A reader of the reports cannot tell them apart.
    /// </summary>
    [Test]
    [Arguments("\"*\"", "true")]
    [Arguments("{\"a\": \"*\", \"b\": 1}", "{\"a\": true}")]
    [Arguments("[{\"a\": \"*\"}]", "[{\"a\": true}]")]
    [Arguments("[\"x\", \"*\"]", "[false, true]")]
    [Arguments("[{\"a\": \"*\", \"b\": []}]", "true")]
    public void HiddenValues_DoNotChangeTheReport(string value, string mark)
    {
        string Report(Func<int, string> before, Func<int, string> after) => Render(Enumerable.Range(0, 7).Select(index => InsightPlans.Change(
            $"test_thing.t{index}",
            "update",
            $"{{{Tls}, \"key\": {value.Replace("*", before(index), StringComparison.Ordinal)}}}",
            $"{{\"tls\": \"1.2\", \"key\": {value.Replace("*", after(index), StringComparison.Ordinal)}}}",
            "{}",
            $"{{\"key\": {mark}}}",
            $"{{\"key\": {mark}}}")));

        var same = Report(_ => "SENTINEL-a", _ => "SENTINEL-b");
        var different = Report(index => "SENTINEL-" + index, index => "SENTINEL-n" + index);
        var visibleText = Report(_ => "1.0", _ => "1.2");

        different.Should().Be(same);
        visibleText.Should().Be(same);
        same.Should().NotContain("SENTINEL");
    }

    [Test]
    public void NumberAndText_AreDifferentValues()
    {
        var html = Render(Many(3, _ => "\"size\": 1", _ => "\"size\": 2").Concat(Many(3, _ => "\"size\": \"1\"", _ => "\"size\": \"2\"", "s")));

        html.Should().NotContain("id=\"sc-0\"");
    }

    [Test]
    [Arguments("\"block\": []", "\"block\": [{}]", "block: a change that its table does not show")]
    [Arguments("\"zones\": [\"1\"]", "\"zones\": [\"1\", \"2\"]", "zones |")]
    public void FurtherChange_IsListed_AlsoWithoutARow(string before, string after, string row)
    {
        var plan = Many(5, _ => Tls, _ => "\"tls\": \"1.2\"").Append(InsightPlans.Change("test_thing.odd", "update", $"{{{Tls}, {before}}}", $"{{\"tls\": \"1.2\", {after}}}"));

        InsightPlans.SectionText(Render(plan), Section).Split('\n').Should().ContainInOrder("5 change in exactly this way", "odd", row, "Show the 5 resources");
    }

    [Test]
    public void ImportedResource_DiffersFromTheOthers()
    {
        var plan = Many(6, _ => Tls, _ => "\"tls\": \"1.2\"").ToList();
        plan[2]["change"]!["importing"] = new JsonObject { ["id"] = "x" };

        InsightPlans.SectionText(Render(plan), Section).Split('\n').Should().ContainInOrder("5 change in exactly this way", "t2", "📥 Is imported");
    }

    [Test]
    public void ResourceWithOnlyAPartOfTheChanges_IsNotNamed()
    {
        const string Both = "\"tls\": \"1.2\", \"https\": true";
        var plan = Many(5, _ => Tls + ", \"https\": false", _ => Both).Append(InsightPlans.Change("test_thing.part", "update", $"{{{Tls}, \"https\": true}}", $"{{{Both}}}"));

        InsightPlans.SectionText(Render(plan), Section).Should().Contain("test_thing 5 resources").And.NotContain("part");
    }

    [Test]
    public void ManyFurtherChanges_AreCut_AndTheCardShowsAll()
    {
        var before = string.Join(", ", Enumerable.Range(0, 14).Select(index => $"\"a{index:00}\": \"x\""));
        var plan = Many(5, _ => Tls, _ => "\"tls\": \"1.2\"").Append(InsightPlans.Change("test_thing.odd", "update", $"{{{Tls}, {before}}}", $"{{\"tls\": \"1.2\", {before.Replace("\"x\"", "\"y\"", StringComparison.Ordinal)}}}"));

        var html = Render(plan);

        InsightPlans.SectionText(html, Section).Should().Contain("a09 | x | y").And.NotContain("a10").And.Contain("4 more changes in its card");
        HtmlTestSupport.ResourceTextByAddress(html)["test_thing.odd"].Should().Contain("a13");
    }

    /// <summary>
    /// Builds changed resources.
    /// </summary>
    private static IEnumerable<JsonObject> Many(int count, Func<int, string> before, Func<int, string> after, string prefix = "t")
        => Enumerable.Range(0, count).Select(index => InsightPlans.Change($"test_thing.{prefix}{index}", "update", $"{{{before(index)}}}", $"{{{after(index)}}}"));

    /// <summary>
    /// Renders changes without the metadata line, which has the time.
    /// </summary>
    private static string Render(IEnumerable<JsonObject> changes) => InsightPlans.Render(changes, "--hide-metadata");
}
