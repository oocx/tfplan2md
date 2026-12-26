using System.Text.Json.Nodes;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Tests.HtmlGeneration;

/// <summary>
/// Builds small plans for the tests of the switchable views, and names the report parts these views add.
/// Related feature: docs/features/171-html-output/specification-html-insights.md.
/// </summary>
internal static class InsightPlans
{
    /// <summary>The options that switch every view off.</summary>
    internal static readonly string[] AllOff = ["--no-html-change-map", "--no-html-resource-previews", "--no-html-value-explanations"];

    /// <summary>The TestData plan with 57 changes in four modules that shows every view of the first delivery step.</summary>
    internal static readonly string ShopPlanPath = Path.Combine("TestData", "Html", "insight-views-plan.json");

    /// <summary>The findings of that plan.</summary>
    internal static readonly string ShopFindingsPath = Path.Combine("TestData", "Html", "insight-views.sarif");

    /// <summary>
    /// Renders the TestData plan with its findings.
    /// </summary>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The HTML report.</returns>
    internal static string RenderShop(params string[] extraArgs)
        => HtmlTestSupport.Render(
            new TerraformPlanParser().Parse(File.ReadAllText(ShopPlanPath)),
            mappingPath: null,
            ["--code-analysis-results", ShopFindingsPath, .. extraArgs]).Html;

    /// <summary>
    /// Renders a plan built from resource changes.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The HTML report.</returns>
    internal static string Render(IEnumerable<JsonObject> changes, params string[] extraArgs)
        => HtmlTestSupport.Render(Parse(changes, []), mappingPath: null, extraArgs).Html;

    /// <summary>
    /// Renders a plan with configuration references.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="references">The references of root module attributes: resource, attribute, reference.</param>
    /// <returns>The HTML report.</returns>
    internal static string RenderWithReferences(IEnumerable<JsonObject> changes, params (string Address, string Attribute, string Reference)[] references)
        => HtmlTestSupport.Render(Parse(changes, references), mappingPath: null).Html;

    /// <summary>
    /// Builds a resource change.
    /// </summary>
    /// <param name="address">The address; a module path is optional.</param>
    /// <param name="action">The action: <c>create</c>, <c>update</c>, <c>delete</c>, <c>replace</c> or <c>no-op</c>.</param>
    /// <param name="before">The state before the change as JSON, or <c>null</c>.</param>
    /// <param name="after">The state after the change as JSON, or <c>null</c>.</param>
    /// <param name="unknown">The <c>after_unknown</c> tree as JSON.</param>
    /// <param name="beforeSensitive">The <c>before_sensitive</c> tree as JSON.</param>
    /// <param name="afterSensitive">The <c>after_sensitive</c> tree as JSON.</param>
    /// <returns>The change.</returns>
    internal static JsonObject Change(string address, string action, string? before, string? after, string unknown = "{}", string beforeSensitive = "{}", string afterSensitive = "{}")
    {
        var parts = address.Split('.');
        var type = parts[^2];
        var change = new JsonObject
        {
            ["address"] = address,
            ["mode"] = "managed",
            ["type"] = type,
            ["name"] = parts[^1].Split('[')[0],
            ["provider_name"] = "registry.terraform.io/hashicorp/" + type.Split('_')[0],
            ["change"] = new JsonObject
            {
                ["actions"] = action == "replace" ? new JsonArray("delete", "create") : new JsonArray(action),
                ["before"] = before is null ? null : JsonNode.Parse(before),
                ["after"] = after is null ? null : JsonNode.Parse(after),
                ["after_unknown"] = JsonNode.Parse(unknown),
                ["before_sensitive"] = JsonNode.Parse(beforeSensitive),
                ["after_sensitive"] = JsonNode.Parse(afterSensitive),
            },
        };
        if (parts.Length > 2)
        {
            change["module_address"] = string.Join('.', parts[..^2]);
        }

        return change;
    }

    /// <summary>
    /// Parses a plan built from resource changes and references.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="references">The references of root module attributes.</param>
    /// <returns>The plan.</returns>
    private static TerraformPlan Parse(IEnumerable<JsonObject> changes, (string Address, string Attribute, string Reference)[] references)
    {
        var resources = references.GroupBy(reference => reference.Address).Select(resource => (JsonNode)new JsonObject
        {
            ["address"] = resource.Key,
            ["mode"] = "managed",
            ["type"] = resource.Key.Split('.')[0],
            ["name"] = resource.Key.Split('.')[1],
            ["expressions"] = new JsonObject(resource.GroupBy(reference => reference.Attribute).Select(attribute => KeyValuePair.Create<string, JsonNode?>(
                attribute.Key,
                new JsonObject { ["references"] = new JsonArray([.. attribute.Select(reference => JsonValue.Create(reference.Reference))]) }))),
        });
        return new TerraformPlanParser().Parse(new JsonObject
        {
            ["format_version"] = "1.2",
            ["terraform_version"] = "1.14.0",
            ["resource_changes"] = new JsonArray([.. changes]),
            ["configuration"] = new JsonObject { ["root_module"] = new JsonObject { ["resources"] = new JsonArray([.. resources]) } },
        }.ToJsonString());
    }
}
