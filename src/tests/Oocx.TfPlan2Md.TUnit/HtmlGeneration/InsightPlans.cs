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
    internal static readonly string[] AllOff = ["--no-html-change-map", "--no-html-same-changes", "--no-html-replacement-causes", "--no-html-network-map", "--no-html-traffic-matrix", "--no-html-access-tree", "--no-html-conditional-access-flow", "--no-html-lifecycle-timeline", "--no-html-resource-previews", "--no-html-value-explanations"];

    /// <summary>What can follow the notes and the view of a resource in its card.</summary>
    private static readonly string[] ViewEnds = ["<table class=\"attr-table\"", "<p>No attribute changes", "</article>"];

    /// <summary>The TestData plan with 57 changes in four modules that shows every view of the first delivery step.</summary>
    internal static readonly string ShopPlanPath = Path.Combine("TestData", "Html", "insight-views-plan.json");

    /// <summary>The findings of that plan.</summary>
    internal static readonly string ShopFindingsPath = Path.Combine("TestData", "Html", "insight-views.sarif");

    /// <summary>The TestData plan with groups of equal changes and with replacement chains.</summary>
    internal static readonly string GroupsPlanPath = Path.Combine("TestData", "Html", "insight-groups-plan.json");

    /// <summary>
    /// The TestData plan with networks, Conditional Access policies and storage rules. The preview report shows it too.
    /// </summary>
    internal static readonly string ResourceViewsPlanPath = Path.Combine("TestData", "Html", "insight-resources-plan.json");

    /// <summary>The TestData plan with network security groups and role assignments. The preview report shows it too.</summary>
    internal static readonly string SecurityPlanPath = Path.Combine("TestData", "Html", "insight-security-plan.json");

    /// <summary>
    /// The plan that Terraform 1.14.9 made from a configuration with every kind of reference: direct, through a local
    /// value, a module input, an object, a module output, <c>count</c>, <c>for_each</c> and <c>replace_triggered_by</c>.
    /// </summary>
    internal static readonly string CausesPlanPath = Path.Combine("TestData", "Html", "replacement-causes-plan.json");

    /// <summary>
    /// Renders a TestData plan.
    /// </summary>
    /// <param name="path">The path of the plan.</param>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The HTML report.</returns>
    internal static string RenderFile(string path, params string[] extraArgs)
        => HtmlTestSupport.Render(new TerraformPlanParser().Parse(File.ReadAllText(path)), mappingPath: null, extraArgs).Html;

    /// <summary>
    /// Cuts a section out of a report.
    /// </summary>
    /// <param name="html">The report.</param>
    /// <param name="cssClass">The class of the section.</param>
    /// <returns>The markup without tags, one line per block; empty if the report has no such section.</returns>
    internal static string SectionText(string html, string cssClass)
    {
        var start = html.IndexOf($"<section class=\"{cssClass}\"", StringComparison.Ordinal);
        return start < 0 ? string.Empty : Text(html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)]);
    }

    /// <summary>
    /// Turns markup into text.
    /// </summary>
    /// <param name="markup">The markup.</param>
    /// <returns>The text; each heading, list item, paragraph, row and note starts a new line.</returns>
    internal static string Text(string markup)
    {
        var lines = System.Text.RegularExpressions.Regex.Replace(markup, "<(?:h[2-6]|li|p|div|tr|small|summary)\\b[^>]*>", "\n", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1.5));
        var text = System.Text.RegularExpressions.Regex.Replace(lines, "</t[dh]><t[dh][^>]*>", " | ", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1.5));
        text = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", string.Empty, System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1.5));
        return string.Join('\n', System.Net.WebUtility.HtmlDecode(text).Replace('\u00A0', ' ').Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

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
        => RenderWithReferences(changes, references, []);

    /// <summary>
    /// Renders a plan with configuration references and further options.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="references">The references of root module attributes: resource, attribute, reference.</param>
    /// <param name="extraArgs">Further CLI arguments.</param>
    /// <returns>The HTML report.</returns>
    internal static string RenderWithReferences(IEnumerable<JsonObject> changes, (string Address, string Attribute, string Reference)[] references, string[] extraArgs)
        => HtmlTestSupport.Render(Parse(changes, references), mappingPath: null, extraArgs).Html;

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
    /// <param name="replacePaths">The <c>replace_paths</c> as JSON, or <c>null</c>.</param>
    /// <returns>The change.</returns>
    internal static JsonObject Change(string address, string action, string? before, string? after, string unknown = "{}", string beforeSensitive = "{}", string afterSensitive = "{}", string? replacePaths = null)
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
        if (replacePaths is not null)
        {
            change["change"]!["replace_paths"] = JsonNode.Parse(replacePaths);
        }

        if (parts.Length > 2)
        {
            change["module_address"] = string.Join('.', parts[..^2]);
        }

        return change;
    }

    /// <summary>
    /// Returns the card of a resource without what comes after its first attribute table.
    /// </summary>
    /// <param name="html">The report.</param>
    /// <param name="address">The address.</param>
    /// <returns>The markup of the notes and of the resource's own view; empty if there is no such card.</returns>
    internal static string ViewMarkup(string html, string address)
    {
        var start = html.IndexOf($"data-address=\"{System.Net.WebUtility.HtmlEncode(address)}\"", StringComparison.Ordinal);
        var end = start < 0 ? -1 : ViewEnds.Select(marker => html.IndexOf(marker, start, StringComparison.Ordinal)).Where(index => index >= 0).Min();
        return start < 0 ? string.Empty : html[start..end];
    }

    /// <summary>
    /// Returns the texts of the review notes in the cards.
    /// </summary>
    /// <param name="html">The report.</param>
    /// <returns>The notes in the order of the report.</returns>
    internal static List<string> Notes(string html)
        => html.Split("<p class=\"note\" role=\"note\" data-tone=\"warning\">").Skip(1).Select(part => Text(part[..part.IndexOf("</p>", StringComparison.Ordinal)]))
            .Where(note => !note.Contains("managed both inline and as separate resources", StringComparison.Ordinal)).ToList();

    /// <summary>
    /// Parses a plan built from resource changes and references.
    /// </summary>
    /// <param name="changes">The changes.</param>
    /// <param name="references">The references of root module attributes.</param>
    /// <returns>The plan.</returns>
    internal static TerraformPlan Parse(IEnumerable<JsonObject> changes, (string Address, string Attribute, string Reference)[] references)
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
