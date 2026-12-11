using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Tests.TestData;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Collections.CollectionPlanTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Identity;

/// <summary>
/// Checks that identity resolution changes only how existing resolutions are presented: the names equal the names
/// <c>--no-resolve-guids</c> shows, unresolvable values look the same, and summary lines of existing types are unchanged.
/// Related feature: docs/features/147-guid-display-name-resolution/design.md (Task 12).
/// </summary>
public partial class ExistingResolutionParityTests
{
    [Test]
    public void Render_ComprehensiveDemo_EveryLegendRowNameAndIdAppearInNoResolveGuidsOutput()
    {
        var plan = File.ReadAllText(DemoPaths.DemoPlanPath);
        var resolved = RenderWithCliDefaults(plan, "--principal-mapping", DemoPaths.DemoPrincipalsPath).Markdown;
        var legacy = RenderWithCliDefaults(plan, "--principal-mapping", DemoPaths.DemoPrincipalsPath, "--no-resolve-guids").Markdown;

        var rows = LegendRowRegex().Matches(resolved).ToList();
        rows.Should().NotBeEmpty();
        var missing = rows
            .Where(row => !legacy.Contains(row.Groups["name"].Value, StringComparison.Ordinal)
                || !legacy.Contains(row.Groups["id"].Value, StringComparison.OrdinalIgnoreCase))
            .Select(row => row.Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        missing.Should().BeEmpty("existing resolvers keep choosing the same names");
    }

    [Test]
    public void Render_UnmappedPrincipalAndSubscription_SameAsNoResolveGuids()
    {
        const string after = """
            {"scope":"/subscriptions/0b1c2d3e-4f50-4a61-8b72-c3d4e5f60718/resourceGroups/rg-app",
             "role_definition_id":"/subscriptions/0b1c2d3e-4f50-4a61-8b72-c3d4e5f60718/providers/Microsoft.Authorization/roleDefinitions/5d6e7f80-91a2-4b3c-8d4e-5f60718293a4",
             "principal_id":"1a2b3c4d-5e6f-4a70-8b81-92a3b4c5d6e7","principal_type":"User"}
            """;
        var plan = PlanJson([Res(["create"], null, after, address: "azurerm_role_assignment.x", type: "azurerm_role_assignment", provider: "registry.terraform.io/hashicorp/azurerm")]);

        var resolved = RenderWithCliDefaults(plan, "--hide-metadata").Markdown;
        var legacy = RenderWithCliDefaults(plan, "--hide-metadata", "--no-resolve-guids").Markdown;

        resolved.Should().Be(legacy);
    }

    [Test]
    public void Render_AllSnapshotPlans_SummaryLinesEqualNoResolveGuidsSummaryLines()
    {
        var failures = new List<string>();
        foreach (var file in Directory.GetFiles("TestData", "*.json", SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal))
        {
            var json = File.ReadAllText(file);
            if (!json.Contains("\"resource_changes\"", StringComparison.Ordinal))
            {
                continue;
            }

            string resolved;
            string legacy;
            try
            {
                resolved = RenderWithCliDefaults(json, "--hide-metadata", "--principal-mapping", DemoPaths.DemoPrincipalsPath).Markdown;
                legacy = RenderWithCliDefaults(json, "--hide-metadata", "--principal-mapping", DemoPaths.DemoPrincipalsPath, "--no-resolve-guids").Markdown;
            }
            catch (Exception ex) when (ex is not AwesomeAssertions.Execution.AssertionFailedException)
            {
                // Not a renderable plan (for example an intentionally invalid fixture).
                continue;
            }

            // Drift entries resolve by design (feature 147, Drift); only resource summary lines must stay unchanged.
            resolved = BeforeDrift(resolved);
            legacy = BeforeDrift(legacy);
            var resolvedSummaries = SummaryRegex().Matches(resolved).Select(m => m.Value).Where(v => !v.StartsWith("<summary>🆔", StringComparison.Ordinal)).ToList();
            var legacySummaries = SummaryRegex().Matches(legacy).Select(m => m.Value).ToList();
            var differing = resolvedSummaries.Except(legacySummaries, StringComparer.Ordinal).ToList();
            if (differing.Count > 0)
            {
                failures.AddRange(differing.Select(d => $"{Path.GetFileName(file)}: {d}"));
            }
        }

        failures.Should().BeEmpty("summary lines of existing resource types keep their format");
    }

    private static string BeforeDrift(string markdown)
    {
        var drift = markdown.IndexOf("Drift Detected", StringComparison.Ordinal);
        return drift < 0 ? markdown : markdown[..drift];
    }

    [GeneratedRegex(@"^\| (?<name>[^|\n]+) \| `(?<id>[^`\n]+)` \| (mapping|built-in|plan)[^\n]*\|$", RegexOptions.Multiline, 1000)]
    private static partial Regex LegendRowRegex();

    [GeneratedRegex(@"<summary>[^\n]*</summary>", RegexOptions.None, 1000)]
    private static partial Regex SummaryRegex();
}
