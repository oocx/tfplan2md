using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Invariants over the HTML report of every valid TestData plan: the document is self-contained (R4) and no
/// sensitive value reaches it (R7).
/// Related feature: docs/features/171-html-output/specification.md (R4, R7); architecture.md (§3.4, §3.6).
/// </summary>
public partial class HtmlReportInvariantTests
{
    /// <summary>The sentinel that the synthetic plan marks sensitive everywhere a value can be.</summary>
    private const string Sentinel = "SENTINEL-171-SECRET";

    [Test]
    public void AllTestDataPlans_HtmlIsSelfContained()
    {
        var failures = new List<string>();
        foreach (var (_, planName, plan, mappingPath) in AttributeCompletenessTestSupport.LoadValidTestPlans())
        {
            var (_, html) = HtmlTestSupport.Render(plan, mappingPath);
            failures.AddRange(SelfContainmentProblems(html).Select(problem => $"{planName}: {problem}"));
        }

        string.Join('\n', failures).Should().BeEmpty();
    }

    [Test]
    public void AllTestDataPlans_SensitiveValuesNeverReachHtml()
    {
        var failures = new List<string>();
        foreach (var (_, planName, plan, mappingPath) in AttributeCompletenessTestSupport.LoadValidTestPlans())
        {
            var (_, html) = HtmlTestSupport.Render(plan, mappingPath);
            foreach (var secret in DistinctSensitiveValues(plan))
            {
                if (html.Contains(secret, StringComparison.Ordinal) || html.Contains(WebUtility.HtmlEncode(secret), StringComparison.Ordinal))
                {
                    failures.Add($"{planName}: '{secret}'");
                }
            }
        }

        string.Join('\n', failures).Should().BeEmpty();
    }

    [Test]
    public void SentinelPlan_SensitiveValuesNeverReachHtml()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "html-sensitive-sentinel-plan.json")));
        DistinctSensitiveValues(plan).Should().Contain(value => value.Contains(Sentinel, StringComparison.Ordinal), because: "the plan marks the sentinel sensitive");

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        html.Should().NotContain("SENTINEL-171").And.Contain("(sensitive");
        SelfContainmentProblems(html).Should().BeEmpty();
    }

    /// <summary>
    /// Lists every way <paramref name="html"/> could load or run something from outside the document.
    /// </summary>
    private static IEnumerable<string> SelfContainmentProblems(string html)
    {
        string[] forbiddenTokens = ["<link", "<script", "<iframe", "<img", "<object", "<embed", "<base", " src=", " style=", "url(", "@import"];
        foreach (var forbidden in forbiddenTokens.Where(token => html.Contains(token, StringComparison.OrdinalIgnoreCase)))
        {
            yield return $"contains '{forbidden}'";
        }

        if (EventAttributeRegex().IsMatch(html))
        {
            yield return "has an event handler attribute";
        }

        var externalHref = ExternalHrefRegex().Match(html);
        if (externalHref.Success)
        {
            yield return $"links outside the document: {externalHref.Value}";
        }

        var styles = StyleRegex().Matches(html);
        var csp = CspRegex().Match(html);
        if (styles.Count != 1 || !csp.Success)
        {
            yield return $"has {styles.Count} stylesheets and {(csp.Success ? "a" : "no")} CSP";
            yield break;
        }

        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(styles[0].Groups[1].Value)));
        if (!csp.Groups[1].Value.Contains($"style-src 'sha256-{hash}'", StringComparison.Ordinal))
        {
            yield return "the CSP does not allow the embedded stylesheet";
        }
    }

    /// <summary>
    /// Returns the sensitive string values of resource changes, drift and outputs that never appear unmasked anywhere
    /// in the plan, not even inside a visible value (a subscription ID inside a resource ID), so finding one in the
    /// report means a leak. Short values and booleans are skipped: they occur in the report by coincidence.
    /// </summary>
    private static HashSet<string> DistinctSensitiveValues(TerraformPlan plan)
    {
        var leaves = new List<JsonLeafEntry>();
        foreach (var change in plan.ResourceChanges.Concat(plan.ResourceDrift ?? []).Select(resource => resource.Change))
        {
            leaves.AddRange(AttributeCompletenessTestSupport.FlattenJsonLeaves(change.Before, change.BeforeSensitive, null, isBeforeSide: true));
            leaves.AddRange(AttributeCompletenessTestSupport.FlattenJsonLeaves(change.After, change.AfterSensitive, change.AfterUnknown, isBeforeSide: false));
        }

        foreach (var output in (plan.OutputChanges ?? new Dictionary<string, OutputChange>()).Values)
        {
            leaves.AddRange(OutputLeaves(output.Before, output.BeforeSensitive));
            leaves.AddRange(OutputLeaves(output.After, output.AfterSensitive));
        }

        var strings = leaves.Where(leaf => leaf.Kind == JsonValueKind.String).ToList();
        var visible = strings.Where(leaf => !leaf.IsSensitive).Select(leaf => leaf.Value).ToHashSet(StringComparer.Ordinal);
        return strings
            .Where(leaf => leaf.IsSensitive && leaf.Value.Length >= 6
                && !visible.Any(shown => shown.Contains(leaf.Value, StringComparison.Ordinal)))
            .Select(leaf => leaf.Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>
    /// Flattens an output value; a sensitivity of plain <c>true</c> marks the whole value, as for an object output.
    /// </summary>
    private static List<JsonLeafEntry> OutputLeaves(object? value, object? valueSensitive)
    {
        if (valueSensitive is JsonElement { ValueKind: JsonValueKind.True } && value is JsonElement { ValueKind: JsonValueKind.String } scalar)
        {
            return [new JsonLeafEntry("output", JsonValueKind.String, scalar.GetString()!, false, true, false, scalar, null)];
        }

        return AttributeCompletenessTestSupport.FlattenJsonLeaves(value, valueSensitive, null, isBeforeSide: false);
    }

    [GeneratedRegex("<meta http-equiv=\"Content-Security-Policy\" content=\"([^\"]*)\">", RegexOptions.None, 1000)]
    private static partial Regex CspRegex();

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline, 1000)]
    private static partial Regex StyleRegex();

    [GeneratedRegex(@"<[^>]*\son[a-z]+=", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex EventAttributeRegex();

    [GeneratedRegex("href=\"(?!#)[^\"]*\"", RegexOptions.None, 1000)]
    private static partial Regex ExternalHrefRegex();
}
