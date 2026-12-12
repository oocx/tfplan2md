using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.NamedLists;

/// <summary>
/// Unit tests for qualification, pairing and keyed flattening of name-matched lists (G1, G2, G3, G7).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 2).
/// </summary>
public class NamedListAlignmentTests
{
    private static JsonElement? J(string? json) => json is null ? null : JsonElement.Parse(json);

    private static NamedListAlignment Align(
        string? before,
        string? after,
        string? beforeSensitive = null,
        string? afterSensitive = null,
        string? afterUnknown = null)
        => NamedListAlignment.Build(J(before), J(after), J(beforeSensitive), J(afterSensitive), J(afterUnknown));

    [Test]
    public void Build_ElementInsertedInMiddle_PairsRemainingElementsByName()
    {
        var alignment = Align(
            """{"l":[{"name":"a","v":1},{"name":"c","v":3}]}""",
            """{"l":[{"name":"a","v":1},{"name":"b","v":2},{"name":"c","v":3}]}""");

        alignment.Before["l[\"c\"].v"].Should().Be(new NamedFlatEntry("l[1].v", "3", JsonValueKind.Number));
        alignment.After["l[\"c\"].v"].Should().Be(new NamedFlatEntry("l[2].v", "3", JsonValueKind.Number));
        alignment.Elements.Should().HaveCount(3);
        var added = alignment.Elements.Single(e => e.Name == "b");
        added.ExistsBefore.Should().BeFalse();
        added.ExistsAfter.Should().BeTrue();
        added.AfterSourcePath.Should().Be("l[1]");
        alignment.OrderChanges.Should().BeEmpty();
    }

    [Test]
    public void Build_RenamedElement_ProducesRemovedAndAddedElements()
    {
        var alignment = Align("""{"l":[{"name":"old","v":1}]}""", """{"l":[{"name":"new","v":1}]}""");

        alignment.Elements.Single(e => e.Name == "old").ExistsAfter.Should().BeFalse();
        alignment.Elements.Single(e => e.Name == "new").ExistsBefore.Should().BeFalse();
    }

    [Test]
    public void Build_NamesDifferingOnlyByCase_AreDifferentElements()
    {
        var alignment = Align("""{"l":[{"name":"App"}]}""", """{"l":[{"name":"app"}]}""");

        alignment.Elements.Should().HaveCount(2);
    }

    [Test]
    public void Build_NestedQualifyingList_ProducesNestedKeyedPaths()
    {
        var alignment = Align(
            """{"c":[{"name":"C1","rule":[{"name":"r1","p":"TCP"}]}]}""",
            """{"c":[{"name":"C1","rule":[{"name":"r0","p":"UDP"},{"name":"r1","p":"TCP"}]}]}""");

        alignment.After.Should().ContainKey("c[\"C1\"].rule[\"r1\"].p");
        alignment.After["c[\"C1\"].rule[\"r1\"].p"].SourcePath.Should().Be("c[0].rule[1].p");
        var rule = alignment.Elements.Single(e => e.Name == "r0");
        rule.ParentPath.Should().Be("c[\"C1\"]");
        rule.ListName.Should().Be("rule");
        rule.ListPath.Should().Be("c[\"C1\"].rule");
    }

    [Test]
    public void Build_ThreeLevelNesting_KeysEveryLevel()
    {
        var alignment = Align(null, """{"a":[{"name":"x","b":[{"name":"y","c":[{"name":"z","v":1}]}]}]}""");

        alignment.After.Should().ContainKey("a[\"x\"].b[\"y\"].c[\"z\"].v");
        alignment.ElementOf("a[\"x\"].b[\"y\"].c[\"z\"].v")!.Path.Should().Be("a[\"x\"].b[\"y\"].c[\"z\"]");
    }

    [Test]
    public void Build_QualifyingListInsideNonQualifyingList_IsKeyed()
    {
        var alignment = Align(null, """{"site_config":[{"ip_restriction":[{"name":"x","v":1}]}]}""");

        alignment.After.Should().ContainKey("site_config[0].ip_restriction[\"x\"].v");
        alignment.Elements.Single().ListName.Should().Be("site_config[0].ip_restriction");
    }

    [Test]
    public void Build_DuplicateNameOnOneSide_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"},{"name":"a"}]}""", """{"l":[{"name":"a"}]}"""));

    [Test]
    public void Build_NameUnknownAfterApply_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"}]}""", """{"l":[{"name":"a"}]}""", afterUnknown: """{"l":[{"name":true}]}"""));

    [Test]
    public void Build_ListUnknownAfterApply_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"}]}""", """{}""", afterUnknown: """{"l":true}"""));

    [Test]
    public void Build_ElementUnknownAfterApply_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"}]}""", """{"l":[{"name":"a"}]}""", afterUnknown: """{"l":[true]}"""));

    [Test]
    public void Build_NullName_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":null}]}""", """{"l":[{"name":"a"}]}"""));

    [Test]
    public void Build_EmptyName_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":""}]}""", """{"l":[{"name":"a"}]}"""));

    [Test]
    public void Build_MissingName_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"v":1}]}""", """{"l":[{"name":"a"}]}"""));

    [Test]
    [Arguments("""{"l":[{"name":true}]}""", null)]
    [Arguments(null, """{"l":[{"name":true}]}""")]
    [Arguments(null, """{"l":true}""")]
    public void Build_NameSensitiveOnEitherSide_ListKeepsIndexedPaths(string? beforeSensitive, string? afterSensitive)
        => AssertIndexed(Align("""{"l":[{"name":"a"}]}""", """{"l":[{"name":"a"}]}""", beforeSensitive, afterSensitive));

    [Test]
    public void Build_ElementSensitive_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"}]}""", """{"l":[{"name":"a"}]}""", afterSensitive: """{"l":[true]}"""));

    [Test]
    public void Build_SensitiveAttributeInsideElement_ListStillQualifies()
    {
        var alignment = Align("""{"l":[{"name":"a","p":"x"}]}""", """{"l":[{"name":"a","p":"y"}]}""", afterSensitive: """{"l":[{"p":true}]}""");

        alignment.Elements.Should().ContainSingle();
    }

    [Test]
    public void Build_NonObjectElement_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"},[1]]}""", """{"l":[{"name":"a"}]}"""));

    [Test]
    public void Build_NullElement_ListKeepsIndexedPaths()
        => AssertIndexed(Align("""{"l":[{"name":"a"},null]}""", """{"l":[{"name":"a"}]}"""));

    [Test]
    public void Build_TwoLists_EvaluatedIndependently()
    {
        var alignment = Align(
            """{"l":[{"name":"a"},{"name":"a"}],"m":[{"name":"x","v":1}]}""",
            """{"l":[{"name":"a"}],"m":[{"name":"x","v":2}]}""");

        alignment.After.Should().ContainKey("l[0].name");
        alignment.After.Should().ContainKey("m[\"x\"].v");
    }

    [Test]
    public void Build_SameElementsReordered_ReportsOrderChange()
    {
        var alignment = Align("""{"l":[{"name":"a","v":1},{"name":"b","v":2}]}""", """{"l":[{"name":"b","v":2},{"name":"a","v":1}]}""");

        var order = alignment.OrderChanges.Should().ContainSingle().Subject;
        order.ListPath.Should().Be("l");
        order.BeforeNames.Should().Equal("a", "b");
        order.AfterNames.Should().Equal("b", "a");
    }

    [Test]
    public void Build_ReorderWithContentChange_ReportsNoOrderChange()
        => Align("""{"l":[{"name":"a","v":1},{"name":"b","v":2}]}""", """{"l":[{"name":"b","v":3},{"name":"a","v":1}]}""")
            .OrderChanges.Should().BeEmpty();

    [Test]
    public void Build_ReorderWithAddedElement_ReportsNoOrderChange()
        => Align("""{"l":[{"name":"a"},{"name":"b"}]}""", """{"l":[{"name":"b"},{"name":"a"},{"name":"c"}]}""")
            .OrderChanges.Should().BeEmpty();

    [Test]
    public void Build_ElementAddedOnOneSideOnly_SourcePathsPerSide()
    {
        var alignment = Align("""{"l":[{"name":"gone","v":1}]}""", null);

        alignment.ToSourcePath("l[\"gone\"].v", afterSide: false).Should().Be("l[0].v");
        alignment.ToSourcePath("l[\"gone\"].v", afterSide: true).Should().BeNull();
        alignment.ToSourcePath("other", afterSide: true).Should().Be("other");
    }

    [Test]
    public void Build_NameWithKeySyntax_KeyedPathEscaped()
    {
        var alignment = Align(null, """{"l":[{"name":"a\"].b[\"c","v":1}]}""");

        alignment.After.Should().ContainKey("l[\"a\\\"].b[\\\"c\"].v");
        alignment.ElementOf("l[\"a\\\"].b[\\\"c\"].v")!.Name.Should().Be("a\"].b[\"c");
    }

    [Test]
    public void Build_ValuesFlattenedLikeJsonFlattener()
    {
        const string json = """{"a":"s","b":1.50,"c":true,"d":null,"e":{},"f":[],"g":[{"x":1}]}""";
        var expected = JsonFlattener.ConvertToFlatDictionary(J(json));

        var alignment = Align(null, json);

        alignment.After.ToDictionary(e => e.Key, e => e.Value.Value).Should().BeEquivalentTo(expected);
        alignment.After.Values.Should().OnlyContain(e => alignment.After.ContainsKey(e.SourcePath));
    }

    private static void AssertIndexed(NamedListAlignment alignment)
    {
        alignment.Elements.Should().BeEmpty();
        alignment.Before.Keys.Concat(alignment.After.Keys).Should().OnlyContain(key => !key.Contains("[\"", StringComparison.Ordinal));
    }
}
