using AwesomeAssertions;
using Oocx.TfPlan2Md.Reporting.Diff;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.Reporting.Diff;

/// <summary>
/// Tests the format-neutral line diff that both renderers use for large values.
/// Related feature: docs/features/171-html-output/architecture.md (§3.3).
/// </summary>
public class LineDiffTests
{
    [Test]
    public void Compute_ChangedMiddleLine_ShowsRemovedBeforeAdded()
    {
        var lines = LineDiff.Compute(["{", "  \"a\": 1", "}"], ["{", "  \"a\": 2", "}"]);

        lines.Should().Equal(
            new DiffLine(LineChange.Unchanged, "{"),
            new DiffLine(LineChange.Removed, "  \"a\": 1"),
            new DiffLine(LineChange.Added, "  \"a\": 2"),
            new DiffLine(LineChange.Unchanged, "}"));
    }

    [Test]
    public void Compute_EmptyBefore_AddsEveryLine()
        => LineDiff.Compute([], ["x", "y"]).Should().Equal(
            new DiffLine(LineChange.Added, "x"),
            new DiffLine(LineChange.Added, "y"));

    [Test]
    public void Compute_EmptyAfter_RemovesEveryLine()
        => LineDiff.Compute(["x", "y"], []).Should().Equal(
            new DiffLine(LineChange.Removed, "x"),
            new DiffLine(LineChange.Removed, "y"));

    [Test]
    public void Compute_KeepsEveryLineOfBothSides()
    {
        string[] before = ["a", "b", "c", "d", "e"];
        string[] after = ["b", "x", "d", "e", "f"];

        var lines = LineDiff.Compute(before, after);

        lines.Where(line => line.Change != LineChange.Added).Select(line => line.Text).Should().Equal(before);
        lines.Where(line => line.Change != LineChange.Removed).Select(line => line.Text).Should().Equal(after);
        lines.Count(line => line.Change == LineChange.Unchanged).Should().Be(3);
    }

    [Test]
    public void ComputeLcsPairs_InputOverMatrixLimit_ReturnsNoPairs()
    {
        var lines = Enumerable.Range(0, 3_200).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();

        LineDiff.ComputeLcsPairs(lines, lines).Should().BeEmpty(because: "3,200 × 3,200 cells exceed the limit");
    }
}
