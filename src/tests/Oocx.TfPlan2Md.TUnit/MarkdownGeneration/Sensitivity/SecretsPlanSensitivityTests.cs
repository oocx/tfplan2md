using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.AttributeCompletenessTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Renders the secrets plans, in which every sensitive value contains a marker, in all relevant modes and expects no
/// marker anywhere in the report.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class SecretsPlanSensitivityTests
{
    /// <summary>The text every sensitive value of the plans contains.</summary>
    private const string Marker = "SENTINEL";

    /// <summary>
    /// Verifies that no mode shows a sensitive value, with and without a mapping file.
    /// </summary>
    /// <param name="planName">The plan file under <c>TestData/Html/</c>.</param>
    /// <param name="renderTarget">The render target.</param>
    [Test]
    [MatrixDataSource]
    public void Render_SecretsPlan_ShowsNoSensitiveValueInAnyMode(
        [Matrix("azapi-view-secrets-plan", "azdo-provider-secrets-plan", "azurerm-view-secrets-plan")] string planName,
        [Matrix("github", "azuredevops", "bitbucket")] string renderTarget)
    {
        string[][] modes = [[], ["--show-unchanged-values"], ["--no-resolve-guids"], ["--debug"], ["--show-unchanged-values", "--no-resolve-guids"]];
        string?[] mappings = [null, Path.Combine("TestData", "role-assignment-conditions-principals.json")];
        foreach (var mode in modes)
        {
            foreach (var mapping in mappings)
            {
                var markdown = RenderPlan(planName, mapping, [.. mode, "--render-target", renderTarget]);

                Lines(markdown).Should().BeEmpty($"mode '{string.Join(' ', mode)}' with mapping '{mapping}' must hide every sensitive value");
                markdown.Should().Contain("(sensitive)");
                markdown.Should().Contain("OPEN-171", "a value that is only sensitive in the other state stays visible");

                // Hiding a value must not remove a resource or a row from the report.
                var shown = RenderPlan(planName, mapping, [.. mode, "--render-target", renderTarget, "--show-sensitive"]);
                var hiddenSections = ResourceSections(markdown);
                var shownSections = ResourceSections(shown);
                hiddenSections.Should().HaveCount(shownSections.Count);
                foreach (var (hidden, original) in hiddenSections.Zip(shownSections))
                {
                    TableRows(hidden).Should().BeGreaterThanOrEqualTo(TableRows(original), $"no row may disappear from: {hidden[0]}");
                    if (original.Exists(line => line.Contains(Marker, StringComparison.Ordinal)))
                    {
                        hidden.Should().Contain(line => line.Contains("(sensitive", StringComparison.Ordinal), $"the hidden value must stay visible as a change in: {hidden[0]}");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Verifies that <c>--show-sensitive</c> still shows the values, so the user keeps control.
    /// </summary>
    /// <param name="planName">The plan file under <c>TestData/Html/</c>.</param>
    /// <param name="value">A value that was shown by mistake before.</param>
    [Test]
    [Arguments("azapi-view-secrets-plan", "SENTINEL-171-AZAPI-MOVED")]
    [Arguments("azapi-view-secrets-plan", "SENTINEL-171-AZAPI-VERSION-ONLY")]
    [Arguments("azdo-provider-secrets-plan", "SENTINEL-171-AZDO-large")]
    [Arguments("azurerm-view-secrets-plan", "SENTINEL-171-VIEW-VERSION")]
    [Arguments("azurerm-view-secrets-plan", "SENTINEL-171-VIEW-RULE")]
    [Arguments("azurerm-view-secrets-plan", "SENTINEL-171-VIEW-ACTION")]
    public void Render_ShowSensitive_ShowsValue(string planName, string value)
        => RenderPlan(planName, mapping: null, ["--show-sensitive"]).Should().Contain(value);

    /// <summary>
    /// Splits a report into the lines of each resource, starting with its summary.
    /// </summary>
    private static List<List<string>> ResourceSections(string markdown)
    {
        var sections = new List<List<string>>();
        foreach (var line in markdown.Split('\n'))
        {
            if (line.Contains("<summary>", StringComparison.Ordinal) && line.Contains("<b><code>", StringComparison.Ordinal))
            {
                sections.Add([]);
            }

            if (sections.Count > 0)
            {
                sections[^1].Add(line);
            }
        }

        return sections;
    }

    /// <summary>
    /// Counts the table rows of a section.
    /// </summary>
    private static int TableRows(List<string> section) => section.Count(line => line.StartsWith('|'));

    /// <summary>
    /// Renders a secrets plan.
    /// </summary>
    private static string RenderPlan(string planName, string? mapping, string[] arguments)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", $"{planName}.json")));
        return RenderWithCliPipeline(plan, mapping, arguments).Markdown;
    }

    /// <summary>
    /// Returns the lines that show a marker.
    /// </summary>
    private static List<string> Lines(string markdown)
        => markdown.Split('\n').Where(line => line.Contains(Marker, StringComparison.Ordinal)).ToList();
}
