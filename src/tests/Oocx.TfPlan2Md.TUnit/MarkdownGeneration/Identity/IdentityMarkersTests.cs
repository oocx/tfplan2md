using System.Linq;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the deferred identity markers.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md; ADR-014.
/// </summary>
public class IdentityMarkersTests
{
    [Test]
    public void Find_RawMarkers_ReturnsIndicesInOrder()
    {
        var text = $"a{IdentityMarkers.Create(3)} b{IdentityMarkers.Create(12)}";

        IdentityMarkers.Find(text).Select(match => match.Index).Should().Equal(3, 12);
    }

    [Test]
    [Arguments("&#xE010;7&#xE011;")]
    [Arguments("&#57360;7&#57361;")]
    [Arguments("\\uE0107\\uE011")]
    [Arguments("\\\\uE0107\\\\uE011")]
    public void Find_EncodedMarker_IsRecognised(string marker)
        => IdentityMarkers.Find($"x {marker} y").Single().Index.Should().Be(7);

    [Test]
    public void Strip_MarkersAndAnchor_RemovesBoth()
    {
        var text = $"name{IdentityMarkers.Create(1)}\n{IdentityMarkers.Anchor}\nend";

        IdentityMarkers.Strip(text).Should().Be("name\nend");
    }

    [Test]
    public void Strip_TextWithoutMarkers_ReturnsSameInstance()
    {
        const string text = "plain";

        IdentityMarkers.Strip(text).Should().BeSameAs(text);
    }

    [Test]
    public void Intern_SameEntry_ReturnsSameMarker()
    {
        var table = new IdentityMarkerTable();
        var entry = new DisplayIdentityReference([new DisplayIdentity("Jane", "id-1", "mapping: users")], "id-1", "Jane");

        table.Intern(entry).Should().Be(table.Intern(entry with { Rows = [new DisplayIdentity("Jane", "id-1", "mapping: users")] }));
        table.Intern(entry with { SuffixId = null }).Should().NotBe(table.Intern(entry));
    }
}
