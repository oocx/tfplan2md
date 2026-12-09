using Oocx.TfPlan2Md.Parsing;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.AttributeCompletenessTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Shared helpers for the secret-leak regression tests: render a plan through the full CLI pipeline and isolate one
/// resource's <c>&lt;details&gt;</c> block, so each assertion covers exactly one resource.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
internal static class SensitiveRenderTestSupport
{
    /// <summary>
    /// Renders plan JSON with every registered provider, as the CLI does.
    /// </summary>
    /// <param name="planJson">The Terraform plan JSON.</param>
    /// <param name="extraArgs">Additional CLI arguments, such as <c>--show-sensitive</c>.</param>
    /// <returns>The rendered markdown.</returns>
    internal static string Render(string planJson, params string[] extraArgs)
    {
        var plan = new TerraformPlanParser().Parse(planJson);
        return RenderWithCliPipeline(plan, mappingPath: null, extraArgs).Markdown;
    }

    /// <summary>
    /// Renders a plan from a TestData file with every registered provider.
    /// </summary>
    /// <param name="fileName">The file name under <c>TestData/</c>.</param>
    /// <returns>The rendered markdown.</returns>
    internal static string RenderFile(string fileName) => Render(File.ReadAllText(Path.Combine("TestData", fileName)));

    /// <summary>
    /// Returns the <c>&lt;details&gt;</c> block of the resource whose summary names <paramref name="resourceName"/>.
    /// </summary>
    /// <param name="markdown">The rendered report.</param>
    /// <param name="resourceName">The Terraform local name, as shown in bold in the summary.</param>
    /// <returns>The resource's block, from its <c>&lt;details</c> tag to its closing tag.</returns>
    internal static string ResourceBlock(string markdown, string resourceName)
    {
        var marker = $"<b><code>{resourceName}</code></b>";
        return markdown.Split("<details").Skip(1).Single(block => block.Contains(marker, StringComparison.Ordinal));
    }

    /// <summary>
    /// Returns the resource's <c>&lt;summary&gt;</c> line.
    /// </summary>
    /// <param name="block">A resource block from <see cref="ResourceBlock"/>.</param>
    /// <returns>The summary line.</returns>
    internal static string SummaryLine(string block)
        => block.Split('\n').First(line => line.StartsWith("<summary>", StringComparison.Ordinal));

    /// <summary>
    /// Builds a one-resource plan from a resource change JSON object, with the given sensitivity markers.
    /// </summary>
    /// <param name="type">The resource type.</param>
    /// <param name="providerName">The provider name, such as <c>registry.terraform.io/hashicorp/azurerm</c>.</param>
    /// <param name="actions">The change actions.</param>
    /// <param name="before">The before state JSON, or <c>null</c>.</param>
    /// <param name="after">The after state JSON, or <c>null</c>.</param>
    /// <param name="beforeSensitive">The before sensitivity JSON.</param>
    /// <param name="afterSensitive">The after sensitivity JSON.</param>
    /// <returns>The plan JSON.</returns>
    internal static string Plan(
        string type,
        string providerName,
        string[] actions,
        string? before,
        string? after,
        string beforeSensitive,
        string afterSensitive)
        => $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.14.0",
          "resource_changes": [
            {
              "address": "{{type}}.ex",
              "mode": "managed",
              "type": "{{type}}",
              "name": "ex",
              "provider_name": "{{providerName}}",
              "change": {
                "actions": [{{string.Join(", ", actions.Select(action => $"\"{action}\""))}}],
                "before": {{before ?? "null"}},
                "after": {{after ?? "null"}},
                "after_unknown": {},
                "before_sensitive": {{beforeSensitive}},
                "after_sensitive": {{afterSensitive}}
              }
            }
          ]
        }
        """;
}
