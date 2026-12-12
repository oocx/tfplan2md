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
/// <c>--no-resolve-guids</c> shows, unresolvable values look the same, and summary lines only
/// drop or name IDs that the resource's legend lists.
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

    /// <summary>
    /// Against <c>--no-resolve-guids</c>, a summary line may only lose an ID that the resource's legend lists,
    /// show the legend's name in place of a raw ID, and change the icon of a principal to its kind.
    /// </summary>
    [Test]
    public void Render_AllSnapshotPlans_SummaryLinesOnlyDropOrNameIdsTheLegendLists()
    {
        var failures = new List<string>();
        var droppedIds = 0;
        var namedIds = 0;
        foreach (var file in Directory.GetFiles("TestData", "*.json", SearchOption.TopDirectoryOnly).Append(DemoPaths.DemoPlanPath).Order(StringComparer.Ordinal))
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

            // Drift entries resolve by design (feature 147, Drift); only resource summary lines are compared.
            var resolvedBlocks = ResourceBlocks(BeforeDrift(resolved));
            var legacyBlocks = ResourceBlocks(BeforeDrift(legacy));
            if (resolvedBlocks.Count != legacyBlocks.Count)
            {
                failures.Add($"{Path.GetFileName(file)}: {resolvedBlocks.Count} resources instead of {legacyBlocks.Count}");
                continue;
            }

            foreach (var ((line, body), (legacyLine, _)) in resolvedBlocks.Zip(legacyBlocks))
            {
                var legend = LegendRowRegex().Matches(body)
                    .Where(row => !row.Value.Contains("(ambiguous)", StringComparison.Ordinal))
                    .Select(row => (Name: row.Groups["name"].Value, Id: row.Groups["id"].Value))
                    .ToList();
                var withoutIds = legend.Aggregate(legacyLine, (text, row) => text
                    .Replace($" (<code>{row.Id}</code>)", string.Empty, StringComparison.OrdinalIgnoreCase)
                    .Replace($" ({row.Id})", string.Empty, StringComparison.OrdinalIgnoreCase));
                droppedIds += string.Equals(withoutIds, legacyLine, StringComparison.Ordinal) ? 0 : 1;
                var expected = legend.Aggregate(withoutIds, (text, row) => text
                    .Replace($"{row.Id}</code>", $"{row.Name}</code>", StringComparison.OrdinalIgnoreCase));
                namedIds += string.Equals(withoutIds, expected, StringComparison.Ordinal) ? 0 : 1;

                // A subscription names itself with its own ID, which stays.
                if (!line.Contains("azurerm_subscription ", StringComparison.Ordinal)
                    && !string.Equals(WithoutKindIcon(line), WithoutKindIcon(expected), StringComparison.Ordinal))
                {
                    failures.Add($"{Path.GetFileName(file)}: {line}");
                }
            }
        }

        failures.Should().BeEmpty("a summary line drops or names an ID only when the legend lists it, and then always");
        namedIds.Should().BePositive("the plans contain summary lines that showed the raw ID of a resolved value");
        droppedIds.Should().BePositive("the plans contain summary lines with resolved names");
    }

    /// <summary>
    /// Returns every resource's summary line with the markdown up to the next resource.
    /// </summary>
    private static List<(string Line, string Body)> ResourceBlocks(string markdown)
    {
        var matches = ResourceSummaryRegex().Matches(markdown);
        return matches
            .Select((match, index) => (match.Value, markdown[match.Index..(index + 1 < matches.Count ? matches[index + 1].Index : markdown.Length)]))
            .ToList();
    }

    private static string WithoutKindIcon(string line)
        => KindIconRegex().Replace(line, string.Empty);

    private static string BeforeDrift(string markdown)
    {
        var drift = markdown.IndexOf("Drift Detected", StringComparison.Ordinal);
        return drift < 0 ? markdown : markdown[..drift];
    }

    [GeneratedRegex(@"^\| (?<name>[^|\n]+) \| `(?<id>[^`\n]+)` \| (mapping|built-in|plan)[^\n]*\|$", RegexOptions.Multiline, 1000)]
    private static partial Regex LegendRowRegex();

    [GeneratedRegex("(👤|👥|💻)\u00A0", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex KindIconRegex();

    [GeneratedRegex(@"^<summary>[^\n]*<b><code>[^\n]*</summary>", RegexOptions.Multiline, 1000)]
    private static partial Regex ResourceSummaryRegex();
}
