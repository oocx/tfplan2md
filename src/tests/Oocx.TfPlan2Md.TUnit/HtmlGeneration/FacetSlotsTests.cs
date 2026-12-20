using AwesomeAssertions;
using JsonEmbedGenerator;
using Oocx.TfPlan2Md.HtmlGeneration;
using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using Oocx.TfPlan2Md.HtmlGeneration.Sections;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Tests the numbering of open-ended filter values into the stylesheet's fixed slots and the generated rules that
/// read them.
/// Related feature: docs/features/171-html-output/architecture.md (§3.5.1 facet filters).
/// </summary>
public class FacetSlotsTests
{
    [Test]
    public void Assign_GivesEachValueItsSlot_WhenTheyFit()
    {
        var (entries, slots) = FacetSlots.Assign(["b", "a", "b", "c"], slots: 4, "types");

        entries.Should().Equal(new FacetValue("a", 0, 1), new FacetValue("b", 1, 2), new FacetValue("c", 2, 1));
        slots.Should().BeEquivalentTo(new Dictionary<string, int> { ["a"] = 0, ["b"] = 1, ["c"] = 2 });
    }

    [Test]
    public void Assign_PutsTheValuesBeyondTheSlotsIntoTheLastOne()
    {
        var (entries, slots) = FacetSlots.Assign(["a", "b", "c", "d", "d"], slots: 3, "types");

        entries.Should().Equal(new FacetValue("a", 0, 1), new FacetValue("b", 1, 1), new FacetValue("2 other types", 2, 3));
        slots["c"].Should().Be(2);
        slots["d"].Should().Be(2);
    }

    [Test]
    public void FacetRules_HaveOneRulePerSlot_ForEveryGeneratedConstant()
    {
        var rules = StylesheetBundler.FacetRules();

        rules.Should().StartWith("@layer state{@media screen{");
        rules.Should().Contain($"body:has(#fm-{EmbeddedStylesheet.ModuleSlots - 1}:not(:checked)) [data-fm=\"{EmbeddedStylesheet.ModuleSlots - 1}\"]");
        rules.Should().Contain($"body:has(#fp-{EmbeddedStylesheet.ProviderSlots - 1}:not(:checked)) [data-fp=\"{EmbeddedStylesheet.ProviderSlots - 1}\"]");
        rules.Should().Contain($"body:has(#ft-{EmbeddedStylesheet.TypeSlots - 1}:not(:checked)) [data-ft=\"{EmbeddedStylesheet.TypeSlots - 1}\"]");
        rules.Should().NotContain($"#ft-{EmbeddedStylesheet.TypeSlots}:");
        EmbeddedStylesheet.Css.Should().Contain(rules, because: "the build embeds the generated rules");
    }

    [Test]
    public void ToolbarIds_AreUnique_AndNeverLookLikeDerivedIds()
    {
        var ids = ToolbarIds.All.ToList();

        ids.Should().OnlyHaveUniqueItems();
        string[] derivedPrefixes = ["r-", "m-", "mh-", "lv-", "lvd-", "idp-", "rid-"];
        ids.Should().NotContain(id => derivedPrefixes.Any(prefix => id.StartsWith(prefix, StringComparison.Ordinal)));
    }
}
