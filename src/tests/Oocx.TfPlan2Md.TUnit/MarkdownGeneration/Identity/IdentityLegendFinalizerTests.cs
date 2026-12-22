using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests scope finalization: legend rows, same-name collisions and legend placement.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md; ADR-014.
/// </summary>
public class IdentityLegendFinalizerTests
{
    private static string Marker(IdentityMarkerTable table, string name, string id, string source)
        => table.Intern(new DisplayIdentityReference([new DisplayIdentity(name, id, source)], id, name));

    [Test]
    public void Finalize_TwoIdentities_LegendInFirstAppearanceOrder()
    {
        var table = new IdentityMarkerTable();
        var text = $"<details>\n| a | `👤 Jane{Marker(table, "Jane", "id-2", "mapping: users")}` |\n| b | `👥 Team{Marker(table, "Team", "id-1", "plan: azuread_group.t")}` |\n{IdentityMarkers.Anchor}\n</details>\n";

        var result = IdentityLegendFinalizer.Finalize(text, table);

        result.Should().Be("<details>\n| a | `👤 Jane` |\n| b | `👥 Team` |\n<details><summary>🆔\u00A0Identifiers (2)</summary>\n\n| Name | ID | Source |\n| ------ | ---- | -------- |\n| Jane | `id-2` | mapping: users |\n| Team | `id-1` | plan: azuread_group.t |\n\n</details>\n\n</details>\n");
    }

    [Test]
    public void Finalize_SameNameDifferentIds_ShowsIdInline()
    {
        var table = new IdentityMarkerTable();
        var text = $"`👤 John{Marker(table, "John", "aaaa", "mapping: users")}` `👤 John{Marker(table, "John", "BBBB", "mapping: users")}`";

        var result = IdentityLegendFinalizer.Finalize(text, table);

        result.Should().StartWith("`👤 John (aaaa)` `👤 John (BBBB)`");
    }

    [Test]
    public void Finalize_SameNameSameIdDifferentCase_NoSuffix()
    {
        var table = new IdentityMarkerTable();
        var text = $"`John{Marker(table, "John", "aaaa", "x")}` `John{Marker(table, "John", "AAAA", "x")}`";

        var result = IdentityLegendFinalizer.Finalize(text, table);

        result.Should().StartWith("`John` `John`");
        result.Should().Contain("🆔\u00A0Identifiers (1)");
    }

    [Test]
    public void Finalize_CollisionBetweenSummaryLineAndTable_BothSuffixed()
    {
        var table = new IdentityMarkerTable();
        var text = $"<summary>John{Marker(table, "John", "aaaa", "x")}</summary> `John{Marker(table, "John", "bbbb", "x")}`";

        var result = IdentityLegendFinalizer.Finalize(text, table);

        result.Should().StartWith("<summary>John (aaaa)</summary> `John (bbbb)`");
    }

    [Test]
    public void Finalize_SameIdDifferentNames_TwoRows()
    {
        var table = new IdentityMarkerTable();
        var text = $"`A{Marker(table, "A", "id", "x")}` `B{Marker(table, "B", "id", "y")}`";

        IdentityLegendFinalizer.Finalize(text, table).Should().Contain("🆔\u00A0Identifiers (2)");
    }

    [Test]
    public void Finalize_UpperCaseIdInPlan_LegendShowsIdAsWritten()
    {
        var table = new IdentityMarkerTable();
        var text = $"`Team{Marker(table, "Team", "ABCDEF", "plan: azuread_group.t")}`";

        IdentityLegendFinalizer.Finalize(text, table).Should().Contain("| Team | `ABCDEF` | plan: azuread_group.t |");
    }

    [Test]
    public void Finalize_AmbiguousEntry_ListsEveryCandidate()
    {
        var table = new IdentityMarkerTable();
        var marker = table.Intern(new DisplayIdentityReference(
            [new DisplayIdentity("Jane Doe", "44", "mapping: users (ambiguous)"), new DisplayIdentity("Jane Doe Automation", "44", "mapping: servicePrincipals (ambiguous)")],
            null,
            null));

        var result = IdentityLegendFinalizer.Finalize($"`44`{marker}", table);

        result.Should().StartWith("`44`\n");
        result.Should().Contain("| Jane Doe | `44` | mapping: users (ambiguous) |");
        result.Should().Contain("| Jane Doe Automation | `44` | mapping: servicePrincipals (ambiguous) |");
    }

    [Test]
    public void Finalize_NoAnchor_LegendBeforeLastDetailsClose()
    {
        var table = new IdentityMarkerTable();
        var text = $"<details>\n<summary>x</summary>\n\n| a | `A{Marker(table, "A", "id", "x")}` |\n\n</details>\n";

        var result = IdentityLegendFinalizer.Finalize(text, table);

        result.Should().EndWith("| A | `id` | x |\n\n</details>\n\n</details>\n");
    }

    [Test]
    public void Finalize_NoMarkers_RemovesAnchor()
    {
        var table = new IdentityMarkerTable();

        IdentityLegendFinalizer.Finalize($"a\n{IdentityMarkers.Anchor}\nb", table).Should().Be("a\nb");
    }

    [Test]
    public void Finalize_NameWithMarkdownAndHtml_IsEscapedInLegend()
    {
        var table = new IdentityMarkerTable();
        var text = $"x{Marker(table, "a|b <script>", "id", "mapping: users")}";

        IdentityLegendFinalizer.Finalize(text, table).Should().Contain("| a&#124;b &lt;script&gt; | `id` | mapping: users |");
    }
}
