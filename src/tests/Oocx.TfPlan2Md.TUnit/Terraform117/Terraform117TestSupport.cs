using System.Text.Json.Nodes;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>
/// Renders the Terraform 1.17 test plans in both formats.
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md.
/// </summary>
internal static class Terraform117TestSupport
{
    /// <summary>The space between an icon and its text.</summary>
    internal const string Nbsp = "\u00A0";

    /// <summary>Returns the path of a plan in <c>TestData/tf117</c>.</summary>
    /// <param name="name">The file name without <c>-plan.json</c>.</param>
    /// <returns>The path.</returns>
    internal static string PlanPath(string name) => Path.Combine("TestData", "tf117", $"{name}-plan.json");

    /// <summary>Renders a plan of <c>TestData/tf117</c> in both formats.</summary>
    /// <param name="name">The file name without <c>-plan.json</c>.</param>
    /// <param name="extraArgs">Additional CLI arguments.</param>
    /// <returns>Both reports, with non-breaking spaces replaced by spaces.</returns>
    internal static (string Markdown, string Html) RenderFile(string name, params string[] extraArgs)
        => RenderJson(File.ReadAllText(PlanPath(name)), extraArgs);

    /// <summary>Renders a plan in both formats.</summary>
    /// <param name="planJson">The plan JSON.</param>
    /// <param name="extraArgs">Additional CLI arguments.</param>
    /// <returns>Both reports, with non-breaking spaces replaced by spaces.</returns>
    internal static (string Markdown, string Html) RenderJson(string planJson, params string[] extraArgs)
    {
        var (markdown, html) = HtmlTestSupport.RenderBoth(new TerraformPlanParser().Parse(planJson), extraArgs);
        return (markdown.Replace(Nbsp, " ", StringComparison.Ordinal), html.Replace(Nbsp, " ", StringComparison.Ordinal));
    }

    /// <summary>Returns the <c>&lt;article&gt;</c> of a resource.</summary>
    /// <param name="html">The HTML report.</param>
    /// <param name="id">The id of the article.</param>
    /// <returns>The markup of the card.</returns>
    internal static string Card(string html, string id)
    {
        var start = html.IndexOf($"<article class=\"resource\" id=\"{id}\"", StringComparison.Ordinal);
        return start < 0
            ? throw new InvalidOperationException($"No card with the id '{id}'.")
            : html[start..html.IndexOf("</article>", start, StringComparison.Ordinal)];
    }

    /// <summary>Creates a plan with one resource change.</summary>
    /// <param name="actions">The actions as a JSON array.</param>
    /// <param name="moreResource">More JSON properties of the resource, ending with a comma, or an empty text.</param>
    /// <param name="morePlan">More JSON properties of the plan, starting with a comma, or an empty text.</param>
    /// <returns>The plan JSON.</returns>
    internal static string PlanWith(string actions, string moreResource = "", string morePlan = "")
    {
        var parsed = JsonNode.Parse(actions)!.AsArray().Select(node => node!.GetValue<string>()).ToList();
        var before = parsed is ["create"] ? "null" : """{"input":"old"}""";
        var after = parsed.Contains("create") ? """{"input":"new"}""" : "null";
        return $$"""
        {
          "format_version": "1.2",
          "terraform_version": "1.17.3",
          "resource_changes": [
            {
              "address": "terraform_data.app",
              "mode": "managed",
              "type": "terraform_data",
              "name": "app",
              "provider_name": "terraform.io/builtin/terraform",
              {{moreResource}}
              "change": { "actions": {{actions}}, "before": {{before}}, "after": {{after}}, "after_unknown": {}, "before_sensitive": {}, "after_sensitive": {} }
            }
          ]{{morePlan}}
        }
        """;
    }
}
