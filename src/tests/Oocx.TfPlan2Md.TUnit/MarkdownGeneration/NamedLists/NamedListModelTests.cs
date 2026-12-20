using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.MarkdownGeneration.Summaries;
using Oocx.TfPlan2Md.RenderTargets;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Masking;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.NamedLists;

/// <summary>
/// Model tests for name-matched lists: stage rows, value rules inside elements, summaries and drift (G2, G5, G7, G8,
/// G10, G11).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (sections 4, 8, 9).
/// </summary>
public class NamedListModelTests
{
    private const string Azurerm = "registry.terraform.io/hashicorp/azurerm";

    private static ResourceChangeModel Change(string? before, string? after, ReportModelBuilderOptions? options = null, string? beforeSensitive = null, string? afterSensitive = null, string? afterUnknown = null, string type = "example_resource", string provider = "registry.terraform.io/example/example", string[]? actions = null)
        => BuildModel(PlanJson([Res(actions ?? ["update"], before, after, type: type, provider: provider, beforeSensitive: beforeSensitive, afterSensitive: afterSensitive, afterUnknown: afterUnknown)]), options)
            .Changes.Single();

    [Test]
    public void Build_RowsInsideElement_HaveKeyedNameSourcePathAndRelativeName()
    {
        var change = Change("""{"l":[{"name":"a","v":1}]}""", """{"l":[{"name":"z","v":0},{"name":"a","v":2}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "l[\"a\"].v");
        row.SourcePath.Should().Be("l[1].v");
        row.ElementPath.Should().Be("l[\"a\"]");
        row.RelativeName.Should().Be("v");
        change.NamedElements.Select(e => e.Name).Should().Equal("a", "z");
    }

    [Test]
    public void Build_ShowUnchangedValues_MarksRowsUnchanged()
    {
        var change = Change("""{"l":[{"name":"a","v":1}]}""", """{"l":[{"name":"a","v":2}]}""", new ReportModelBuilderOptions(ShowUnchangedValues: true));

        change.AttributeChanges.Single(r => r.Name == "l[\"a\"].name").IsUnchanged.Should().BeTrue();
        change.AttributeChanges.Single(r => r.Name == "l[\"a\"].v").IsUnchanged.Should().BeFalse();
    }

    [Test]
    public void Build_SensitiveAttributeInElement_IsMasked()
    {
        var change = Change(
            """{"l":[{"name":"a","password":"old"}]}""",
            """{"l":[{"name":"z","password":"x"},{"name":"a","password":"new"}]}""",
            beforeSensitive: """{"l":[{"password":true}]}""",
            afterSensitive: """{"l":[{},{"password":true}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "l[\"a\"].password");
        row.Before.Should().Be("(sensitive)");
        row.After.Should().Be("(sensitive)");
        change.AttributeChanges.Single(r => r.Name == "l[\"z\"].password").After.Should().Be("x");
    }

    [Test]
    public void IsSensitiveAttribute_PerSidePaths_ChecksEachSideWithItsOwnPath()
    {
        var before = new Dictionary<string, string?> { ["l[0].p"] = "true" };
        var after = new Dictionary<string, string?> { ["l[1].p"] = "true" };

        SensitivityHelper.IsSensitiveAttribute("l[0].p", "l[0].p", before, new Dictionary<string, string?>()).Should().BeTrue();
        SensitivityHelper.IsSensitiveAttribute("l[1].p", "l[0].p", before, new Dictionary<string, string?>()).Should().BeFalse();
        SensitivityHelper.IsSensitiveAttribute(null, "l[1].p", before, after).Should().BeTrue();
        SensitivityHelper.IsSensitiveAttribute("l[1].p", null, before, after).Should().BeFalse();
    }

    [Test]
    public void Build_KnownAfterApplyInElement_UsesTopLevelReferenceLabel()
    {
        var change = Change(
            """{"l":[{"name":"a","id":"old"}]}""",
            """{"l":[{"name":"z"},{"name":"a"}]}""",
            afterUnknown: """{"l":[{},{"id":true}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "l[\"a\"].id");
        row.After.Should().Be("(known after apply)");
        change.AttributeChanges.Should().NotContain(r => r.Name == "l[\"z\"].id");
    }

    [Test]
    public void Build_PrimitiveCollectionInMovedElement_ComparesElementsByName()
    {
        var change = Change(
            """{"pool":[{"name":"a","ips":["1","2"]},{"name":"b","ips":["9"]}]}""",
            """{"pool":[{"name":"new","ips":["5"]},{"name":"a","ips":["1","2","3"]},{"name":"b","ips":["9"]}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "pool[\"a\"].ips");
        row.SourcePath.Should().Be("pool[1].ips");
        row.Collection!.After.Count(e => e.Status == Oocx.TfPlan2Md.Reporting.Models.CollectionElementStatus.Added).Should().Be(1);
        change.AttributeChanges.Should().NotContain(r => r.Name == "pool[\"b\"].ips");
    }

    [Test]
    public void Build_CaseOnlyAzureIdChangeInElement_RowSuppressedAndElementHidden()
    {
        const string id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg/providers/Microsoft.Network/virtualNetworks/vnet";
        var markdown = RenderWithCliDefaults(PlanJson([Res(
            ["update"],
            $$"""{"l":[{"name":"a","subnet_id":"{{id}}"}],"x":1}""",
            $$"""{"l":[{"name":"z","subnet_id":"{{id}}"},{"name":"a","subnet_id":"{{id.ToUpperInvariant()}}"}],"x":1}""",
            type: "azurerm_example",
            provider: Azurerm)])).Markdown;

        markdown.Should().Contain("`z`");
        markdown.Should().NotContain("`a`");
    }

    [Test]
    public void Build_LargeValueInElement_ClassifiedWithSourcePath()
    {
        var large = string.Join("\\n", Enumerable.Range(0, 40).Select(i => $"line {i}"));
        var change = Change("""{"l":[{"name":"a","s":"x"}]}""", $$"""{"l":[{"name":"a","s":"{{large}}"}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "l[\"a\"].s");
        row.IsLarge.Should().BeTrue();
        row.SourcePath.Should().Be("l[0].s");
    }

    [Test]
    public void Build_OrderOnlyChange_OneOrderRowWithListPath()
    {
        var change = Change("""{"l":[{"name":"a"},{"name":"b"}]}""", """{"l":[{"name":"b"},{"name":"a"}]}""");

        var row = change.AttributeChanges.Should().ContainSingle().Subject;
        row.Name.Should().Be("l");
        row.Collection!.OrderChanged.Should().BeTrue();
    }

    [Test]
    public void BuildChangedAttributesSummary_AddedAndChangedElements_NamesEachElementOnce()
    {
        var change = Change(
            """{"l":[{"name":"a","v":1,"w":1},{"name":"b","v":1}]}""",
            """{"l":[{"name":"a","v":2,"w":2},{"name":"b","v":1},{"name":"c","v":1}]}""");

        change.ChangedAttributesSummary.Should().Be("2\u00A0🔧\u00A0🔄\u00A0l <code>a</code>, ➕\u00A0l <code>c</code>");
    }

    [Test]
    public void BuildChangedAttributesSummary_OrderOnlyChange_CountsListOnce()
    {
        var change = Change("""{"l":[{"name":"a"},{"name":"b"}]}""", """{"l":[{"name":"b"},{"name":"a"}]}""");

        change.ChangedAttributesSummary.Should().Be("1\u00A0🔧\u00A0l");
    }

    [Test]
    public void BuildChangedAttributesSummary_RuleCollectionGroup_NamesRulesAndCollections()
    {
        var change = Change(
            """{"priority":100,"network_rule_collection":[{"name":"C","priority":1,"rule":[{"name":"r1","protocols":["TCP"]}]}]}""",
            """{"priority":100,"network_rule_collection":[{"name":"C","priority":1,"rule":[{"name":"r1","protocols":["UDP"]},{"name":"r2","protocols":["TCP"]}]},{"name":"N","priority":2,"rule":[]}]}""",
            type: "azurerm_firewall_policy_rule_collection_group",
            provider: Azurerm);

        change.ChangedAttributesSummary.Should().Be(
            "3\u00A0🔧\u00A0🔄\u00A0rule <code>r1</code>, ➕\u00A0rule <code>r2</code>, ➕\u00A0network_rule_collection <code>N</code>");
    }

    [Test]
    public void BuildUpdateSummary_NamedElements_UsesKeyedElementPaths()
    {
        var change = Change("""{"x":1,"l":[]}""", """{"x":2,"l":[{"name":"a"}]}""");

        new ResourceSummaryBuilder().BuildSummary(change).Should().EndWith("Changed: l[\"a\"], x");
    }

    [Test]
    public void BuildReplaceSummary_NamedElements_CountsEntries()
    {
        var change = Change("""{"l":[{"name":"a","v":1,"w":1}]}""", """{"l":[{"name":"a","v":2,"w":2}]}""", actions: ["delete", "create"]);

        new ResourceSummaryBuilder().BuildSummary(change).Should().EndWith("(1 changed)");
    }

    [Test]
    public void BuildResourceDrift_ElementChangedByDrift_UsesKeyedPaths()
    {
        var model = BuildModel(PlanJson(
            [Res(["update"], """{"x":1}""", """{"x":2}""", address: "example_resource.other")],
            [Res(["update"], """{"l":[{"name":"a","v":1},{"name":"b","v":1}]}""", """{"l":[{"name":"b","v":1},{"name":"a","v":2}]}""")]));

        model.Drift.Select(d => d.AttributePath).Should().Equal("l[\"a\"].v");
    }

    [Test]
    public void BuildResourceDrift_ElementAddedByDrift_EntriesOnlyForThatElement()
    {
        var model = BuildModel(PlanJson(
            [Res(["update"], """{"x":1}""", """{"x":2}""", address: "example_resource.other")],
            [Res(["update"], """{"l":[{"name":"a","v":1},{"name":"b","v":1}]}""", """{"l":[{"name":"new","v":3},{"name":"a","v":1},{"name":"b","v":1}]}""")]));

        model.Drift.Select(d => d.AttributePath).Should().Equal("l[\"new\"].name", "l[\"new\"].v");
    }

    [Test]
    public void BuildResourceDrift_ElementRemovedByDrift_EntriesOnlyForThatElement()
    {
        var model = BuildModel(PlanJson(
            [Res(["update"], """{"x":1}""", """{"x":2}""", address: "example_resource.other")],
            [Res(["update"], """{"l":[{"name":"a","v":1},{"name":"b","v":1}]}""", """{"l":[{"name":"b","v":1}]}""")]));

        model.Drift.Select(d => d.AttributePath).Should().Equal("l[\"a\"].name", "l[\"a\"].v");
    }

    [Test]
    public void BuildResourceDrift_SensitiveAttributeInElement_IsMasked()
    {
        var model = BuildModel(PlanJson(
            [Res(["update"], """{"x":1}""", """{"x":2}""", address: "example_resource.other")],
            [Res(["update"], """{"l":[{"name":"a","p":"old"}]}""", """{"l":[{"name":"z","p":"q"},{"name":"a","p":"new"}]}""", beforeSensitive: """{"l":[{"p":true}]}""", afterSensitive: """{"l":[{},{"p":true}]}""")]));

        var entry = model.Drift.Single(d => d.AttributePath == "l[\"a\"].p");
        entry.Before.Should().Be("(sensitive)");
        entry.After.Should().Be("(sensitive)");
        new MarkdownRenderer().Render(model).Should().NotContain("old").And.NotContain("new`");
    }

    [Test]
    public void BuildResourceDrift_RelevantMode_SelectsByAddressWithKeyedPaths()
    {
        var drift = Res(["update"], """{"l":[{"name":"a","v":1}]}""", """{"l":[{"name":"a","v":2}]}""", address: "example_resource.main");
        var unrelated = Res(["update"], """{"l":[{"name":"a","v":1}]}""", """{"l":[{"name":"a","v":2}]}""", address: "example_resource.unrelated");

        var model = BuildModel(
            PlanJson([Res(["update"], """{"x":1}""", """{"x":2}""")], [drift, unrelated]),
            new ReportModelBuilderOptions(DriftDisplayMode: DriftDisplayMode.Relevant));

        model.Drift.Should().ContainSingle().Which.Addresses.Should().Equal("example_resource.main");
        model.Drift.Single().AttributePath.Should().Be("l[\"a\"].v");
    }

    [Test]
    public void BuildResourceDrift_NoneMode_NoEntries()
    {
        var model = BuildModel(
            PlanJson([Res(["update"], """{"x":1}""", """{"x":2}""")], [Res(["update"], """{"l":[{"name":"a","v":1}]}""", """{"l":[{"name":"a","v":2}]}""")]),
            new ReportModelBuilderOptions(DriftDisplayMode: DriftDisplayMode.None));

        model.Drift.Should().BeEmpty();
    }

    [Test]
    public void GroupDrift_SameKeyedPathAcrossResources_GroupsTogether()
    {
        var model = BuildModel(PlanJson(
            [Res(["update"], """{"x":1}""", """{"x":2}""", address: "example_resource.other")],
            [
                Res(["update"], """{"l":[{"name":"a","v":1}]}""", """{"l":[{"name":"a","v":2}]}""", address: "example_resource.one"),
                Res(["update"], """{"l":[{"name":"q","v":0},{"name":"a","v":1}]}""", """{"l":[{"name":"q","v":0},{"name":"a","v":2}]}""", address: "example_resource.two"),
            ]));

        model.Drift.Should().ContainSingle().Which.Addresses.Should().Equal("example_resource.one", "example_resource.two");
    }

    [Test]
    public void Build_NestedPropertyAndDottedMapKey_NeverCollideRegardlessOfOrder()
    {
        var first = Change(
            """{"a":{"b":"old"},"a.b":"stable"}""",
            """{"a":{"b":"new"},"a.b":"stable"}""",
            new ReportModelBuilderOptions(ShowUnchangedValues: true));
        var reversed = Change(
            """{"a.b":"stable","a":{"b":"old"}}""",
            """{"a.b":"stable","a":{"b":"new"}}""",
            new ReportModelBuilderOptions(ShowUnchangedValues: true));

        AssertSeparate(first);
        AssertSeparate(reversed);

        static void AssertSeparate(ResourceChangeModel change)
        {
            var nested = change.AttributeChanges.Single(r => r.Name == "a.b");
            nested.Before.Should().Be("old");
            nested.After.Should().Be("new");
            nested.IsUnchanged.Should().BeFalse();

            var dotted = change.AttributeChanges.Single(r => r.Name == "[\"a.b\"]");
            dotted.Before.Should().Be("stable");
            dotted.After.Should().Be("stable");
            dotted.IsUnchanged.Should().BeTrue();
        }
    }

    [Test]
    public void Build_LiteralKeyEndingWithClosingBracket_QuotesPropertyWithoutCrashing()
    {
        var change = Change(null, """{"foo]":{"bar":"val"}}""", actions: ["create"]);

        var row = change.AttributeChanges.Should().ContainSingle().Subject;
        row.Name.Should().Be("[\"foo]\"].bar");
        row.After.Should().Be("val");
    }

    [Test]
    public void Build_ComputedDottedTagKey_ResolvesKnownAfterApplyAndPreservesPlainTags()
    {
        var update = Change(
            """{"tags":{"env":"prod","kubernetes.io/app":"v1"}}""",
            """{"tags":{"env":"prod","kubernetes.io/app":null}}""",
            afterUnknown: """{"tags":{"kubernetes.io/app":true}}""",
            options: new ReportModelBuilderOptions(ShowUnchangedValues: true));

        var dottedTag = update.AttributeChanges.Single(r => r.Name == "tags[\"kubernetes.io/app\"]");
        dottedTag.Before.Should().Be("v1");
        dottedTag.After.Should().Be("(known after apply)");
        dottedTag.IsUnchanged.Should().BeFalse();

        var plainTag = update.AttributeChanges.Single(r => r.Name == "tags.env");
        plainTag.IsUnchanged.Should().BeTrue();
    }

    [Test]
    public void Build_DottedPropertyInsideNamedElement_UsesBracketedRelativeName()
    {
        var change = Change(
            """{"l":[{"name":"a","k.1":"old"}]}""",
            """{"l":[{"name":"a","k.1":"new"}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "l[\"a\"][\"k.1\"]");
        row.ElementPath.Should().Be("l[\"a\"]");
        row.RelativeName.Should().Be("[\"k.1\"]");
        row.Before.Should().Be("old");
        row.After.Should().Be("new");
    }

    [Test]
    public void Build_SensitivityIsolation_DoesNotLeakNestedIntoLiteralDottedKeyOrViceVersa()
    {
        var nestedMarked = Change(
            null,
            """{"a":{"b":"SECRET_NESTED"},"a.b":"VISIBLE_LITERAL"}""",
            afterSensitive: """{"a":true}""",
            actions: ["create"]);

        nestedMarked.AttributeChanges.Single(r => r.Name == "a.b").After.Should().Be("(sensitive)");
        nestedMarked.AttributeChanges.Single(r => r.Name == "[\"a.b\"]").After.Should().Be("VISIBLE_LITERAL");

        var literalMarked = Change(
            null,
            """{"a":{"b":"VISIBLE_NESTED"},"a.b":"SECRET_LITERAL"}""",
            afterSensitive: """{"a.b":true}""",
            actions: ["create"]);

        literalMarked.AttributeChanges.Single(r => r.Name == "a.b").After.Should().Be("VISIBLE_NESTED");
        literalMarked.AttributeChanges.Single(r => r.Name == "[\"a.b\"]").After.Should().Be("(sensitive)");
    }

    [Test]
    public void Build_ScalarTypeChangeInsideNamedElement_RetainsRowAndQuotesStringSide()
    {
        var change = Change(
            """{"l":[{"name":"a","flag":true}]}""",
            """{"l":[{"name":"a","flag":"true"}]}""");

        var row = change.AttributeChanges.Single(r => r.Name == "l[\"a\"].flag");
        row.IsUnchanged.Should().BeFalse();
        row.Before.Should().Be("true");
        row.After.Should().Be("\"true\"");
    }
}
