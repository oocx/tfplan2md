using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Models;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.NamedLists;

/// <summary>
/// Unit tests for element status, visibility, order and summary entries of the named element tree (G5, G10).
/// Related feature: docs/features/158-name-matched-object-lists/design.md (section 5).
/// </summary>
public class NamedElementTreeTests
{
    private static NamedElementModel E(string list, string name, string? parent = null, bool before = true, bool after = true)
    {
        var listPath = parent is null ? list : $"{parent}.{list}";
        return new NamedElementModel($"{listPath}[\"{name}\"]", listPath, list, name, parent, before, after, before ? "b" : null, after ? "a" : null);
    }

    private static AttributeChangeModel R(string name, string? element = null, bool unchanged = false)
        => new()
        {
            Name = element is null ? name : $"{element}.{name}",
            ElementPath = element,
            RelativeName = name,
            IsUnchanged = unchanged
        };

    [Test]
    public void Build_StatusFromExistenceAndRows()
    {
        var added = E("l", "add", before: false);
        var removed = E("l", "rem", after: false);
        var changed = E("l", "chg");
        var unchanged = E("l", "same");

        var tree = NamedElementTree.Build(
            [R("v", added.Path), R("v", removed.Path), R("v", changed.Path), R("v", unchanged.Path, unchanged: true)],
            [added, removed, changed, unchanged],
            includeUnchanged: false);

        tree.Find(added.Path)!.Status.Should().Be(NamedElementStatus.Added);
        tree.Find(removed.Path)!.Status.Should().Be(NamedElementStatus.Removed);
        tree.Find(changed.Path)!.Status.Should().Be(NamedElementStatus.Changed);
        tree.Find(unchanged.Path)!.Status.Should().Be(NamedElementStatus.Unchanged);
        tree.Items.Select(i => i.Node!.Element.Name).Should().Equal("add", "chg", "rem");
    }

    [Test]
    public void Build_ShowUnchangedValues_UnchangedElementVisible()
    {
        var unchanged = E("l", "same");

        var tree = NamedElementTree.Build([R("v", unchanged.Path, unchanged: true)], [unchanged], includeUnchanged: true);

        tree.Items.Should().ContainSingle();
        tree.Find(unchanged.Path)!.Marker.Should().Be("⏺️");
    }

    [Test]
    public void Build_ParentWithOnlyNestedChanges_StatusChangedWithoutOwnRows()
    {
        var parent = E("c", "C1");
        var child = E("rule", "r1", parent.Path, before: false);
        var sibling = E("rule", "r2", parent.Path);

        var tree = NamedElementTree.Build([R("p", child.Path)], [parent, child, sibling], includeUnchanged: false);

        var node = tree.Find(parent.Path)!;
        node.Status.Should().Be(NamedElementStatus.Changed);
        node.Rows.Should().BeEmpty();
        node.Items.Should().ContainSingle().Which.Node!.Element.Name.Should().Be("r1");
    }

    [Test]
    public void Build_RowsAndGroupsInterleavedByName()
    {
        var element = E("b_list", "x", before: false);

        var tree = NamedElementTree.Build([R("c_attr"), R("a_attr")], [element], includeUnchanged: false);

        tree.Items.Select(i => i.Row?.Name ?? i.Node!.Element.ListName).Should().Equal("a_attr", "b_list", "c_attr");
    }

    [Test]
    public void Build_TenElements_OrderedByNameNotIndex()
    {
        var elements = Enumerable.Range(0, 11).Select(i => E("l", $"n{10 - i:00}", before: false)).ToList();

        var tree = NamedElementTree.Build([], elements, includeUnchanged: false);

        tree.Items.Select(i => i.Node!.Element.Name).Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Test]
    public void ChangedEntries_AddedElementWithNestedElements_CountsAddedElementOnly()
    {
        var parent = E("c", "C1", before: false);
        var child = E("rule", "r1", parent.Path, before: false);

        var entries = NamedElementTree.Build([R("p", child.Path)], [parent, child], false).ChangedEntries();

        entries.Should().ContainSingle().Which.Node!.Element.Name.Should().Be("C1");
    }

    [Test]
    public void ChangedEntries_ParentWithOnlyNestedChanges_CountsNestedOnly()
    {
        var parent = E("c", "C1");
        var child = E("rule", "r1", parent.Path);

        var entries = NamedElementTree.Build([R("p", child.Path)], [parent, child], false).ChangedEntries();

        entries.Should().ContainSingle().Which.Node!.Element.Name.Should().Be("r1");
    }

    [Test]
    public void ChangedEntries_ChangedParentWithOwnAndNestedChanges_CountsBoth()
    {
        var parent = E("c", "C1");
        var child = E("rule", "r1", parent.Path, after: false);

        var entries = NamedElementTree.Build([R("priority", parent.Path), R("p", child.Path)], [parent, child], false).ChangedEntries();

        entries.Select(e => e.Node!.Element.Name).Should().Equal("C1", "r1");
    }

    [Test]
    public void ChangedEntries_AttributesOutsideNamedLists_CountAsRows()
    {
        var element = E("l", "x", before: false);

        var entries = NamedElementTree.Build([R("location"), R("v", element.Path)], [element], false).ChangedEntries();

        entries.Should().HaveCount(2);
        entries[0].Node!.Element.Name.Should().Be("x");
        entries[1].Row!.Name.Should().Be("location");
    }
}
