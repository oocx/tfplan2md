using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the writer's identity scopes: finalization on dispose and the safety strip in <c>Build</c>.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md; ADR-014.
/// </summary>
public class IdentityLegendRenderingTests
{
    private static string Marker(IdentityMarkerTable table, string name, string id)
        => table.Intern(new IdentityMarkerEntry([new IdentityLegendRow(name, id, "mapping: users")], id, name));

    [Test]
    public void BeginResource_WithMarkerTable_WritesLegendAtAnchor()
    {
        var table = new IdentityMarkerTable();
        var writer = new MarkdownWriter { IdentityMarkerTable = table };

        using (writer.BeginResource("a.b"))
        {
            writer.DetailsOpen("summary");
            writer.Raw($"| principal | `👤 Jane{Marker(table, "Jane", "id-1")}` |\n\n");
            writer.IdentityLegendAnchor();
            writer.DetailsClose();
        }

        var markdown = writer.Build();

        markdown.Should().Contain("| principal | `👤 Jane` |");
        markdown.Should().Contain("<details><summary>🆔\u00A0Identifiers (1)</summary>");
        markdown.Should().Contain("| Jane | `id-1` | mapping: users |");
        markdown.Should().NotContain("").And.NotContain("");
    }

    [Test]
    public void BeginIdentityScope_TwoScopes_EachGetsOwnLegend()
    {
        var table = new IdentityMarkerTable();
        var writer = new MarkdownWriter { IdentityMarkerTable = table };

        foreach (var name in new[] { "Jane", "Sam" })
        {
            using (writer.BeginIdentityScope())
            {
                writer.Raw($"`{name}{Marker(table, name, name + "-id")}`\n");
            }
        }

        var markdown = writer.Build();

        markdown.Split("🆔\u00A0Identifiers (1)").Length.Should().Be(3);
    }

    [Test]
    public void IdentityLegendAnchor_WithoutMarkerTable_WritesNothing()
    {
        var writer = new MarkdownWriter();
        writer.Raw("a\n");
        writer.IdentityLegendAnchor();

        writer.Build().Should().Be("a\n");
    }

    [Test]
    public void Build_MarkerOutsideScope_IsStripped()
    {
        var table = new IdentityMarkerTable();
        var writer = new MarkdownWriter { IdentityMarkerTable = table };
        writer.Raw($"`Jane{Marker(table, "Jane", "id")}`\n");

        writer.Build().Should().Be("`Jane`\n");
    }
}
