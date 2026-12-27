using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.Terraform117.Terraform117TestSupport;

namespace Oocx.TfPlan2Md.Tests.Terraform117;

/// <summary>
/// Verifies the replacement that keeps the old object (<c>destroy = false</c>).
/// Related feature: docs/features/171-html-output/specification-terraform-1-17.md (Part 1).
/// </summary>
public class ReplaceKeepTests
{
    /// <summary>The note in markdown.</summary>
    private const string MarkdownNote = "> ⏏️ Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer managed by Terraform (`destroy = false`).";

    /// <summary>The note in HTML.</summary>
    private const string HtmlNote = "<p class=\"note\" role=\"note\" data-tone=\"warning\">⏏️ Terraform creates a replacement but does not destroy the old object. The old object stays in place and is no longer managed by Terraform (<code>destroy = false</code>).</p>";

    /// <summary>Verifies that both orders have their own summary row and mark, and count neither as replaced nor as destroyed.</summary>
    /// <param name="actions">The actions as Terraform writes them.</param>
    [Test]
    [Arguments("""["create","forget"]""")]
    [Arguments("""["forget","create"]""")]
    public void BothOrders_AreTheirOwnKindOfChange(string actions)
    {
        var (markdown, html) = RenderJson(PlanWith(actions));

        markdown.Should().Contain("| ⏏️ Replace, keep old | 1 | 1 terraform_data |\n| **Total** | **1** | |")
            .And.NotContain("| ♻️ Replace |").And.NotContain("| ❌ Destroy |").And.NotContain("| ⏏️ Forget |")
            .And.Contain("<summary>♻️ terraform_data <b><code>app</code></b> — *Old object is kept*")
            .And.Contain(MarkdownNote);
        html.Should().Contain("<li>⏏️ 1 replaced object stays in place without Terraform</li>")
            .And.NotContain("replaced</li>").And.NotContain("destroyed</li>")
            .And.Contain("id=\"fa-replace-keep\" checked> ⏏️ Replace, keep old (1)")
            .And.NotContain("id=\"fa-replace\"").And.NotContain("id=\"fa-delete\"")
            .And.Contain("<li data-action=\"replace-keep\"")
            .And.Contain("<span data-action=\"replace-keep\" title=\"Replace, keep old\">");
        Card(html, "r-terraform_data-app").Should().Contain("data-action=\"replace-keep\"").And.Contain("<strong>⏏️ Replace, keep old</strong>").And.Contain(HtmlNote);
    }

    /// <summary>Verifies the counts of a plan of Terraform 1.17 that has both kinds of replacement, in both templates.</summary>
    /// <param name="template">The markdown template.</param>
    [Test]
    [Arguments("default")]
    [Arguments("summary")]
    public void RealPlan_CountsBothKindsOfReplacement(string template)
    {
        var (markdown, html) = RenderFile("reasons", "--template", template);

        markdown.Should().Contain("| ♻️ Replace | 4 | 4 terraform_data |\n| ⏏️ Replace, keep old | 2 | 2 terraform_data |\n| ❌ Destroy | 7 | 7 terraform_data |")
            .And.Contain("| **Total** | **15** | |");
        html.Should().Contain("<li>♻️ 4 resources are replaced</li><li>⏏️ 2 replaced objects stay in place without Terraform</li>");
    }

    /// <summary>
    /// Verifies for every changed resource in the test plans, with all their provider views, that a replacement that keeps
    /// the old object shows the same as an ordinary one, apart from the marks of the new kind of change, and that it
    /// shows no value that the plans with secrets mark as sensitive.
    /// </summary>
    [Test]
    public void AllReplacements_ShowTheSameValuesWhenTheOldObjectIsKept()
    {
        var failures = new List<string>();
        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles("TestData", "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            if (ParsePlan(file) is not { } plan)
            {
                continue;
            }

            var replaced = plan["resource_changes"]!.AsArray().OfType<JsonObject>().Where(IsTwoSided).ToList();
            if (replaced.Count == 0)
            {
                continue;
            }

            types.UnionWith(replaced.Select(resource => resource["type"]!.GetValue<string>()));
            replaced.ForEach(resource => resource["change"]!["actions"] = new JsonArray("delete", "create"));
            var expected = Render(plan);
            replaced.ForEach(resource => resource["change"]!["actions"] = new JsonArray("create", "forget"));
            var actual = Render(plan);
            Compare(failures, $"{file} (markdown)", expected.Markdown, WithoutMarks(actual.Markdown, isHtml: false));
            Compare(failures, $"{file} (HTML)", expected.Html, WithoutMarks(actual.Html, isHtml: true));
            if ((actual.Markdown + actual.Html).Contains("SENTINEL", StringComparison.Ordinal))
            {
                failures.Add($"{file} shows a sensitive value");
            }
        }

        string.Join('\n', failures).Should().BeEmpty();
        types.Should().Contain(["azurerm_role_assignment", "azapi_resource", "azurerm_network_security_group", "azurerm_firewall_policy_rule_collection_group", "azuredevops_variable_group", "azuread_group", "msgraph_resource"]);
    }

    /// <summary>Records the first line that differs.</summary>
    /// <param name="failures">The failures so far.</param>
    /// <param name="name">The name of the report.</param>
    /// <param name="expected">The report of the ordinary replacement.</param>
    /// <param name="actual">The report of the replacement that keeps the old object, without its marks.</param>
    private static void Compare(List<string> failures, string name, string expected, string actual)
    {
        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var index = Enumerable.Range(0, Math.Max(expectedLines.Length, actualLines.Length))
            .FirstOrDefault(i => expectedLines.ElementAtOrDefault(i) != actualLines.ElementAtOrDefault(i), -1);
        if (index >= 0)
        {
            failures.Add($"{name}:\n  expected: {expectedLines.ElementAtOrDefault(index)}\n  actual:   {actualLines.ElementAtOrDefault(index)}");
        }
    }

    /// <summary>Returns the resource changes of a plan in both formats, in HTML with one tag per line.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>Both reports from the first resource on.</returns>
    private static (string Markdown, string Html) Render(JsonObject plan)
    {
        var (markdown, html) = RenderJson(plan.ToJsonString(), "--show-unchanged-values");
        return (From(markdown, "## Resource Changes"), From(html, "<h2 id=\"changes").Replace("<", "\n<", StringComparison.Ordinal));
    }

    /// <summary>Returns the part of a report that starts with a text.</summary>
    /// <param name="report">The report.</param>
    /// <param name="start">The text.</param>
    /// <returns>The rest of the report.</returns>
    private static string From(string report, string start) => report[Math.Max(0, report.IndexOf(start, StringComparison.Ordinal))..];

    /// <summary>Removes what a report adds for a replacement that keeps the old object.</summary>
    /// <param name="report">The report.</param>
    /// <param name="isHtml">Whether it is the HTML report.</param>
    /// <returns>The report as it is for an ordinary replacement.</returns>
    private static string WithoutMarks(string report, bool isHtml) => isHtml
        ? report.Replace(HtmlNote.Replace("<", "\n<", StringComparison.Ordinal), string.Empty, StringComparison.Ordinal)
            .Replace("replace-keep", "replace", StringComparison.Ordinal)
            .Replace("⏏️ Replace, keep old", "♻️ Replace", StringComparison.Ordinal)
            .Replace("♻️⏏️", "♻️", StringComparison.Ordinal)
        : report.Replace($"{MarkdownNote}\n>\n", string.Empty, StringComparison.Ordinal)
            .Replace($"{MarkdownNote}\n\n", string.Empty, StringComparison.Ordinal)
            .Replace(" — *Old object is kept* | ", " — ", StringComparison.Ordinal)
            .Replace(" | *Old object is kept*", string.Empty, StringComparison.Ordinal)
            .Replace(" — *Old object is kept*", string.Empty, StringComparison.Ordinal)
            .Replace("♻️⏏️", "♻️", StringComparison.Ordinal);

    /// <summary>Tests whether a resource changes from one object to another, so that it can be replaced.</summary>
    /// <param name="resource">The resource change.</param>
    /// <returns><c>true</c> for updates and replacements.</returns>
    private static bool IsTwoSided(JsonObject resource)
        => resource["change"] is JsonObject change
            && change["before"] is JsonObject
            && change["after"] is JsonObject
            && change["actions"] is JsonArray actions
            && (actions.Count == 2 || actions[0]!.GetValue<string>() == "update");

    /// <summary>Reads a test file when it is a plan that tfplan2md can render.</summary>
    /// <param name="file">The path.</param>
    /// <returns>The plan, or <c>null</c>.</returns>
    private static JsonObject? ParsePlan(string file)
    {
        try
        {
            var json = File.ReadAllText(file);
            new TerraformPlanParser().Parse(json);
            return JsonNode.Parse(json) is JsonObject plan && plan["resource_changes"] is JsonArray ? plan : null;
        }
        catch (Exception exception) when (exception is JsonException or TerraformPlanParseException)
        {
            return null;
        }
    }
}
