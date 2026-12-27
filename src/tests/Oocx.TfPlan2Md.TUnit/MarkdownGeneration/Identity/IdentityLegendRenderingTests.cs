using System;
using System.IO;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration.Identity;
using Oocx.TfPlan2Md.MarkdownGeneration.Rendering;
using Oocx.TfPlan2Md.RenderTargets.Bitbucket;
using Oocx.TfPlan2Md.Reporting.Values;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Tests the writer's identity scopes: finalization on dispose and the safety strip in <c>Build</c>, and
/// the legend with <c>--details open</c> and for Bitbucket.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md; ADR-014.
/// </summary>
public class IdentityLegendRenderingTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(7.5);

    private static string Marker(IdentityMarkerTable table, string name, string id)
        => table.Intern(new DisplayIdentityReference([new DisplayIdentity(name, id, "mapping: users")], id, name));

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

    /// <summary>
    /// Verifies that <c>--details open</c> opens the resources but keeps their legends collapsed.
    /// </summary>
    [Test]
    public void Render_DetailsOpen_LegendStaysCollapsed()
    {
        var markdown = RenderSample("--details", "open");

        markdown.Should().Contain("<details open", "the resources are expanded");
        markdown.Should().Contain("<details><summary>🆔\u00A0Identifiers (");
        Regex.Matches(markdown, "<details[^>]*open[^>]*>\\s*<summary>🆔", RegexOptions.None, RegexTimeout).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that the Bitbucket target, which has no details blocks, shows the legend like <c>Provider settings</c>:
    /// its summary as a plain line, then the table.
    /// </summary>
    [Test]
    public void Render_BitbucketTarget_LegendDegradesLikeProviderSettings()
    {
        var markdown = BitbucketMarkdownPostProcessor.Process(RenderSample("--render-target", "bitbucket"));

        markdown.Should().NotContain("<details").And.NotContain("<summary").And.NotContain("</details");
        Regex.IsMatch(markdown, "\n\n🆔[ \u00A0]Identifiers \\(\\d+\\)\n\n\\| Name \\| ID \\| Source \\|\n\\| -+ \\| -+ \\| -+ \\|\n\\| ", RegexOptions.None, RegexTimeout).Should().BeTrue();
        Regex.IsMatch(markdown, "\n\nProvider settings\n\n\\| ", RegexOptions.None, RegexTimeout).Should().BeTrue("the legend degrades the same way");
    }

    /// <summary>
    /// Renders the sample plan through the command-line composition.
    /// </summary>
    private static string RenderSample(params string[] args)
        => RenderWithCliDefaults(
            File.ReadAllText(Path.Combine("TestData", "identity-resolution-plan.json")),
            ["--hide-metadata", "--principal-mapping", Path.Combine("TestData", "identity-resolution-principals.json"), .. args]).Markdown;
}
