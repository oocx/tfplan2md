using System.Text.Json;
using AwesomeAssertions;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using TUnit.Core;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Pins how a whole-object <c>relevant_attributes</c> entry (<c>"attribute": []</c>) renders: as the bare
/// resource address, without a trailing dot.
/// Related issue: docs/issues/168-issue-674-review-fixes/analysis.md (defect 4).
/// </summary>
public class WholeObjectRelevantAttributeRenderingTests
{
    private readonly MarkdownRenderer _renderer = new();

    [Test]
    public void Render_WholeObjectEntryInOtherPlanInputs_ShowsBareAddress()
    {
        var model = BuildModel(
            changes: [MakeResourceChange("example_resource.web", ["update"], new { tag = "old" }, new { tag = "new" })],
            relevantAttributes:
            [
                new RelevantAttribute("module.acr.azurerm_private_endpoint.this", []),
                new RelevantAttribute("example_resource.kv", ["vault_uri"])
            ]);

        var otherInputs = ExtractDetailsBlock(_renderer.Render(model), "Other plan inputs");

        otherInputs.Should().Contain("- `module.acr.azurerm_private_endpoint.this`\n");
        otherInputs.Should().NotContain("module.acr.azurerm_private_endpoint.this.`");
        otherInputs.Should().Contain("- `example_resource.kv.vault_uri`\n");
    }

    [Test]
    public void Render_WholeObjectEntryInForcedReplacementAnnotation_ShowsBareAddress()
    {
        var model = BuildModel(
            changes:
            [
                MakeResourceChange(
                    "example_resource.web",
                    ["delete", "create"],
                    new { source = "old" },
                    new { source = "new" },
                    [["source"]])
            ],
            configuration: MakeConfiguration(("example_resource.web", "source", "example_resource.source")),
            relevantAttributes: [new RelevantAttribute("example_resource.source", [])]);

        var markdown = _renderer.Render(model);

        model.Changes[0].ForcedReplacementAnnotations.Should().ContainSingle();
        markdown.Should().Contain("**Forced replacement** — `source` reads `example_resource.source`.");
        markdown.Should().NotContain("`example_resource.source.`");
    }

    [Test]
    public void Render_WholeObjectEntryInDependsOnAnnotation_ShowsBareAddress()
    {
        var model = BuildModel(
            changes:
            [
                MakeResourceChange(
                    "example_resource.web",
                    ["delete", "create"],
                    new { source = "old", input = "a" },
                    new { source = "new", input = "b" },
                    [["source"]])
            ],
            configuration: MakeConfiguration(("example_resource.web", "input", "data.example_data.current")),
            relevantAttributes: [new RelevantAttribute("data.example_data.current", [])]);

        var markdown = _renderer.Render(model);

        model.Changes[0].DependsOnAnnotations.Should().ContainSingle();
        markdown.Should().Contain("**Depends on:** `data.example_data.current`");
        markdown.Should().NotContain("`data.example_data.current.`");
    }

    private static string ExtractDetailsBlock(string markdown, string summaryText)
    {
        var start = markdown.IndexOf(summaryText, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        var end = markdown.IndexOf("</details>", start, StringComparison.Ordinal);
        end.Should().BeGreaterThan(start);
        return markdown[start..end];
    }

    private static ReportModel BuildModel(
        IReadOnlyList<ResourceChange> changes,
        JsonElement? configuration = null,
        IReadOnlyList<RelevantAttribute>? relevantAttributes = null)
    {
        var plan = new TerraformPlan(
            "1.2",
            "1.14.0",
            changes,
            Configuration: configuration,
            RelevantAttributes: relevantAttributes);

        return new ReportModelBuilder().Build(plan);
    }

    private static ResourceChange MakeResourceChange(
        string address,
        IReadOnlyList<string> actions,
        object? before,
        object? after,
        IReadOnlyList<IReadOnlyList<object>>? replacePaths = null)
    {
        var segments = address.Split('.');

        return new ResourceChange(
            address,
            null,
            "managed",
            segments[^2],
            segments[^1],
            "registry.terraform.io/example/example",
            new Change(
                actions,
                before is null ? null : JsonSerializer.SerializeToElement(before),
                after is null ? null : JsonSerializer.SerializeToElement(after),
                new { },
                new { },
                new { },
                replacePaths));
    }

    private static JsonElement MakeConfiguration((string Address, string Expression, string Reference) resource)
    {
        return JsonSerializer.SerializeToElement(new
        {
            root_module = new
            {
                resources = new[]
                {
                    new
                    {
                        address = resource.Address,
                        expressions = new Dictionary<string, object>
                        {
                            [resource.Expression] = new { references = new[] { resource.Reference } }
                        }
                    }
                }
            }
        });
    }
}
