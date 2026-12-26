using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Oocx.TfPlan2Md.HtmlGeneration.Assets;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration;
using Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;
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
    public void AllTestDataPlans_IdsAreUniqueAndEveryLinkResolves()
    {
        var failures = new List<string>();
        foreach (var (_, planName, plan, mappingPath) in AttributeCompletenessTestSupport.LoadValidTestPlans())
        {
            var (_, html) = HtmlTestSupport.Render(plan, mappingPath);
            failures.AddRange(IdProblems(html).Select(problem => $"{planName}: {problem}"));
        }

        string.Join('\n', failures).Should().BeEmpty();
    }

    /// <summary>
    /// Addresses chosen so that ids derived by appending to another id would collide: a large value of
    /// <c>terraform_data.example</c> and the resource <c>terraform_data.example-lv0</c>.
    /// </summary>
    [Test]
    public void AddressesThatLookLikeDerivedIds_GetDistinctIds()
    {
        var large = new string('x', 400);
        var planJson = $$"""
            {
              "format_version": "1.2",
              "terraform_version": "1.14.0",
              "resource_changes": [
                {{Resource("terraform_data.example", "example", large)}},
                {{Resource("terraform_data.example-lv0", "example-lv0", "short")}},
                {{Resource("terraform_data.example-lv-0", "example-lv-0", "short")}}
              ]
            }
            """;

        var (_, html) = HtmlTestSupport.Render(new TerraformPlanParser().Parse(planJson), mappingPath: null);

        html.Should().Contain("class=\"large-value\"", because: "the first resource has a large value");
        IdProblems(html).Should().BeEmpty();

        static string Resource(string address, string name, string input) => $$"""
            {
              "address": "{{address}}",
              "mode": "managed",
              "type": "terraform_data",
              "name": "{{name}}",
              "provider_name": "terraform.io/builtin/terraform",
              "change": { "actions": ["create"], "before": null, "after": { "input": "{{input}}" }, "after_unknown": {}, "before_sensitive": false, "after_sensitive": {} }
            }
            """;
    }

    /// <summary>A sensitive action config value shows only its placeholder; an unknown one says so (R7).</summary>
    [Test]
    public void SensitiveActionConfig_NeverReachesHtml()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "tf114", "actions-sensitive-config-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        html.Should().NotContain("secret-value");
        html.Should().Contain("<th scope=\"row\"><code>api_key</code></th><td><code data-kind=\"sensitive\">(sensitive)</code></td>");
        html.Should().Contain("<th scope=\"row\"><code>retries</code></th><td><code data-kind=\"unknown\">⏳\u00A0known after apply</code></td>");
        html.Should().Contain("<code>https://example.com</code>");
    }

    [Test]
    public void AllTestDataPlans_SensitiveValuesNeverReachHtml()
    {
        var failures = new List<string>();
        foreach (var (_, planName, plan, mappingPath) in AttributeCompletenessTestSupport.LoadValidTestPlans())
        {
            var (_, html) = HtmlTestSupport.Render(plan, mappingPath);
            // A whole-list mark on azuredevops variables is ignored in both formats (issue 167, decision 2): the names
            // and values markdown shows are shown, and everything else stays checked.
            var shownByMarkdown = plan.ResourceChanges.Any(change => change.Type is "azuredevops_variable_group" or "azuredevops_build_definition")
                ? AttributeCompletenessTestSupport.RenderWithCliPipeline(plan, mappingPath).Markdown
                : string.Empty;
            foreach (var secret in DistinctSensitiveValues(plan).Where(value => !shownByMarkdown.Contains(value, StringComparison.Ordinal)))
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
    /// The AzureRM views mask what the generic rows mask (171 review #7): a rule field that Terraform marks sensitive only
    /// at the rule's old position stays hidden after the rule moves, and a sensitive ABAC condition version stays out of
    /// the condition heading while the condition itself shows.
    /// </summary>
    [Test]
    public void AzureRmViewSecrets_NeverReachHtml()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", "azurerm-view-secrets-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        html.Should().NotContain("SENTINEL-171-VIEW")
            .And.Contain("<section class=\"rule-table\"", because: "the rule table is shown, with the field masked")
            .And.Contain("Condition (ABAC version (sensitive)):", because: "the condition shows without its version");
    }

    /// <summary>
    /// The AzAPI views hide every value on the side that Terraform marks sensitive, in objects and in JSON text: body
    /// paths, list objects that move, large values, output values, a whole resource, metadata, tags and the ABAC condition
    /// with its version.
    /// </summary>
    /// <param name="extraArgs">Further CLI arguments, separated by spaces.</param>
    [Test]
    [Arguments("")]
    [Arguments("--show-unchanged-values")]
    public void AzApiViewSecrets_NeverReachHtml(string extraArgs)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", "azapi-view-secrets-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null, extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        html.Should().NotContain("SENTINEL-171")
            .And.Contain("visible-setting", because: "the list table is shown, with the marked cell masked")
            .And.Contain("visible-item", because: "a positional list table is shown too")
            .And.Contain("visible-state", because: "the other output values are shown")
            .And.Contain("Condition (ABAC version (sensitive)):", because: "the condition shows without its version");
        SelfContainmentProblems(html).Should().BeEmpty();
        IdProblems(html).Should().BeEmpty();
    }

    /// <summary>
    /// The card header and the module heading identify every instance, so the card needs no address line; a card without
    /// attributes is not empty.
    /// </summary>
    [Test]
    public void CardHeaders_IdentifyEveryInstance()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "sibling-resource-headings-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        html.Should().Contain("app_nsg[0]</code></h").And.Contain("app_nsg[1]</code></h")
            .And.Contain("complex_app[\"blue\"]</code></h")
            .And.Contain("module.network</code>")
            .And.NotContain("<p>Address ");
        var minimal = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "minimal-plan.json")));
        var (_, minimalHtml) = HtmlTestSupport.Render(minimal, mappingPath: null);
        minimalHtml.Should().Contain("No attributes.");
        var bare = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "outputs-with-azure-ids-plan.json")));
        var (_, bareHtml) = HtmlTestSupport.Render(bare, mappingPath: null);
        bareHtml.Should().NotContain("<div></div></details>", because: "a provider view without content gets the note too");
    }

    /// <summary>
    /// The plan that covers the AzAPI views keeps the document rules: unique ids, resolved links, nothing loaded.
    /// </summary>
    [Test]
    public void AzApiViews_AreSelfContainedWithUniqueIds()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", "azapi-views-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        SelfContainmentProblems(html).Should().BeEmpty();
        IdProblems(html).Should().BeEmpty();
        html.Should().NotContain("s3cr3t-value");
        DocumentationLinkRegex().Count(html).Should().BeGreaterThan(5, because: "each known type links to its documentation");
    }

    /// <summary>
    /// A row a provider view claims keeps its annotations (171 review #7): the replacement marker of a rule field is
    /// written in the rule table, once.
    /// </summary>
    [Test]
    public void ClaimedRuleRows_KeepTheirReplacementMarker()
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", "azurerm-rule-markers-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null);

        var start = html.IndexOf("<section class=\"rule-table\"", StringComparison.Ordinal);
        start.Should().BeGreaterThan(0, because: "the collection is shown as a rule table");
        var table = html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)];
        table.Should().Contain("forces replacement");
        html.Split("forces replacement").Length.Should().Be(2, because: "the marker is written once");
    }

    /// <summary>
    /// Azure DevOps secrets that Terraform does not mark sensitive stay hidden, as in the markdown provider views:
    /// <c>secret_variable</c> values, <c>is_secret</c> variables on either side of a change (large ones included),
    /// <c>secret_value</c> and per-element marks; also after a variable is removed, renamed, unchanged, moved between
    /// the lists or stops being secret. Plain variable values still show.
    /// </summary>
    /// <param name="extraArgs">Further CLI arguments, separated by spaces.</param>
    [Test]
    [Arguments("")]
    [Arguments("--show-unchanged-values")]
    [Arguments("--no-resolve-guids")]
    [Arguments("--debug")]
    public void AzureDevOpsProviderSecrets_NeverReachHtml(string extraArgs)
    {
        var plan = new TerraformPlanParser().Parse(File.ReadAllText(Path.Combine("TestData", "Html", "azdo-provider-secrets-plan.json")));

        var (_, html) = HtmlTestSupport.Render(plan, mappingPath: null, extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        html.Should().NotContain("SENTINEL-171-AZDO")
            .And.Contain("visible-plain")
            .And.Contain("visible-build-value")
            .And.Contain("now-visible-plain", because: "a variable that stops being secret shows its new value");
        SelfContainmentProblems(html).Should().BeEmpty();
    }

    /// <summary>
    /// A value that only the other state marks sensitive stays visible (the rule of issue 173): every <c>OPEN-</c> value of
    /// the secrets plans is in the report, in the modes that show the resource's attributes.
    /// </summary>
    /// <param name="planName">The plan file under <c>TestData/Html/</c>.</param>
    /// <param name="extraArgs">Further CLI arguments, separated by spaces.</param>
    [Test]
    [MatrixDataSource]
    public void SecretsPlans_PublicValuesStayVisible(
        [Matrix("azapi-view-secrets-plan", "azdo-provider-secrets-plan", "azurerm-view-secrets-plan")] string planName,
        [Matrix("", "--show-unchanged-values", "--no-resolve-guids")] string extraArgs)
    {
        var json = File.ReadAllText(Path.Combine("TestData", "Html", $"{planName}.json"));
        var values = PublicValueRegex().Matches(json).Select(match => match.Value).Distinct(StringComparer.Ordinal).ToList();
        values.Should().NotBeEmpty();

        var (_, html) = HtmlTestSupport.Render(new TerraformPlanParser().Parse(json), mappingPath: null, extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        values.Where(value => !html.Contains(value, StringComparison.Ordinal)).Should().BeEmpty();
        html.Should().NotContain("SENTINEL");
        IdProblems(html).Should().BeEmpty();
    }

    /// <summary>
    /// A mark that a change adds to a JSON text body hides the value in the old text too, where it is the same, even after
    /// its list moved; an old value that differs was public and stays visible.
    /// </summary>
    [Test]
    public void AzApiJsonText_MarkAddedToSameValue_HidesBothSides()
    {
        static string Body(string password, string other, bool reversed)
        {
            string[] items = ["{\\\"id\\\":\\\"" + password + "\\\"}", "{\\\"id\\\":\\\"" + other + "\\\"}"];
            return "{\\\"properties\\\":{\\\"password\\\":\\\"" + password + "\\\",\\\"pin\\\":\\\"" + other + "\\\",\\\"items\\\":[" + string.Join(',', reversed ? items.Reverse() : items) + "]}}";
        }

        var plan = SensitiveRenderTestSupport.Plan(
            "azapi_resource",
            "registry.terraform.io/azure/azapi",
            ["update"],
            $$"""{"type":"Microsoft.Foo/bars@2024-01-01","name":"n","body":"{{Body("SENTINEL-171-SAME", "OPEN-171-OLD", reversed: false)}}"}""",
            $$"""{"type":"Microsoft.Foo/bars@2024-01-01","name":"n","body":"{{Body("SENTINEL-171-SAME", "SENTINEL-171-NEW", reversed: true)}}"}""",
            "{}",
            """{"body":true}""");

        var (_, html) = HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan), mappingPath: null, "--show-unchanged-values");

        html.Should().NotContain("SENTINEL-171").And.Contain("OPEN-171-OLD");
    }

    /// <summary>
    /// Verifies that a condition inside JSON text is hidden on both sides when the new state marks the same text
    /// sensitive while another value of the body changes (review #14).
    /// </summary>
    [Test]
    [Arguments("2.0", "")]
    [Arguments("2.0", "--show-unchanged-values")]
    [Arguments("1.0", "")]
    public void AzApiJsonText_UnchangedConditionGetsMark_StaysHidden(string oldVersion, string extraArgs)
    {
        static string Body(string version, string description)
            => "{\\\"properties\\\":{\\\"condition\\\":\\\"@Resource[Microsoft.Storage/storageAccounts:name] StringEquals 'SENTINEL-171-condition'\\\",\\\"conditionVersion\\\":\\\"" + version + "\\\",\\\"description\\\":\\\"" + description + "\\\"}}";

        var plan = SensitiveRenderTestSupport.Plan(
            "azapi_resource",
            "registry.terraform.io/azure/azapi",
            ["update"],
            $$"""{"type":"Microsoft.Authorization/roleAssignments@2022-04-01","name":"n","body":"{{Body(oldVersion, "OPEN-171-old")}}"}""",
            $$"""{"type":"Microsoft.Authorization/roleAssignments@2022-04-01","name":"n","body":"{{Body("2.0", "SENTINEL-171-new")}}"}""",
            "{}",
            """{"body":true}""");

        var (_, html) = HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan), mappingPath: null, extraArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        html.Should().NotContain("SENTINEL-171").And.Contain("OPEN-171-old");
    }

    /// <summary>
    /// Verifies that a sensitive JSON text body that is known only after apply is not shown as removed (review #14).
    /// </summary>
    [Test]
    public void AzApiJsonText_SensitiveUnknownBody_ShowsKnownAfterApply()
    {
        var plan = SensitiveRenderTestSupport.Plan(
            "azapi_resource",
            "registry.terraform.io/azure/azapi",
            ["update"],
            """{"type":"Microsoft.Foo/bars@2024-01-01","name":"n","body":"{\"properties\":{\"pin\":\"OPEN-171-old\"}}"}""",
            """{"type":"Microsoft.Foo/bars@2024-01-01","name":"n"}""",
            "{}",
            """{"body":true}""").Replace("\"after_unknown\": {}", "\"after_unknown\": {\"body\":true}", StringComparison.Ordinal);

        var (_, html) = HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan), mappingPath: null);

        html.Should().Contain("known after apply").And.Contain("OPEN-171-old");
    }

    /// <summary>
    /// Lists duplicate ids, and in-page links, labels, popover invokers and dialog commands whose target does not exist.
    /// </summary>
    private static IEnumerable<string> IdProblems(string html)
    {
        var ids = IdRegex().Matches(html).Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)).ToList();
        foreach (var duplicate in ids.GroupBy(id => id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            yield return $"id '{duplicate.Key}' is used {duplicate.Count()} times";
        }

        var known = ids.ToHashSet(StringComparer.Ordinal);
        foreach (var target in InternalHrefRegex().Matches(html).Select(match => WebUtility.HtmlDecode(match.Groups[1].Value)).Where(target => !known.Contains(target)).Distinct(StringComparer.Ordinal))
        {
            yield return $"link to '#{target}' has no target";
        }

        foreach (var reference in AriaLabelledByRegex().Matches(html).Select(match => match.Groups[1].Value).Where(reference => !known.Contains(reference)).Distinct(StringComparer.Ordinal))
        {
            yield return $"aria-labelledby '{reference}' has no target";
        }

        foreach (var reference in IdReferenceRegex().Matches(html)
            .Select(match => (Attribute: match.Groups[1].Value, Target: WebUtility.HtmlDecode(match.Groups[2].Value)))
            .Where(reference => !known.Contains(reference.Target))
            .Distinct())
        {
            yield return $"{reference.Attribute} '{reference.Target}' has no target";
        }
    }

    /// <summary>
    /// Lists every way <paramref name="html"/> could load or run something from outside the document.
    /// </summary>
    private static IEnumerable<string> SelfContainmentProblems(string html)
    {
        string[] forbiddenTokens = ["<link", "<iframe", "<img", "<object", "<embed", "<base", " src=", " style=", "url(", "@import"];

        // The hatching of a drawing refers to a pattern in the same drawing. Any other address is forbidden.
        var withoutPatterns = html.Replace(" fill=\"url(#ht-", " fill=\"(#ht-", StringComparison.Ordinal);
        foreach (var forbidden in forbiddenTokens.Where(token => withoutPatterns.Contains(token, StringComparison.OrdinalIgnoreCase)))
        {
            yield return $"contains '{forbidden}'";
        }

        if (EventAttributeRegex().IsMatch(html))
        {
            yield return "has an event handler attribute";
        }

        // A documentation link of an azapi resource is the only link out of the report, in exactly the form HtmlWriter writes.
        var externalHref = ExternalHrefRegex().Match(DocumentationLinkRegex().Replace(html, "<a>"));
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

        // Exactly one script, the embedded one, allowed by its hash and nothing else (R4, §3.4).
        var scripts = ScriptRegex().Matches(html);
        if (scripts.Count != 1 || html.Split("<script", StringSplitOptions.None).Length != 2
            || !string.Equals(scripts[0].Groups[1].Value, EmbeddedScript.Js, StringComparison.Ordinal))
        {
            yield return $"has {scripts.Count} script elements, or one that is not the embedded script";
            yield break;
        }

        var scriptHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(EmbeddedScript.Js)));
        if (!csp.Groups[1].Value.Contains($"script-src 'sha256-{scriptHash}'", StringComparison.Ordinal))
        {
            yield return "the CSP does not allow the embedded script";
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

    [GeneratedRegex("OPEN-171-[A-Za-z0-9-]*[A-Za-z0-9]", RegexOptions.None, 1000)]
    private static partial Regex PublicValueRegex();

    [GeneratedRegex("<meta http-equiv=\"Content-Security-Policy\" content=\"([^\"]*)\">", RegexOptions.None, 1000)]
    private static partial Regex CspRegex();

    [GeneratedRegex("<script>(.*?)</script>", RegexOptions.Singleline, 1000)]
    private static partial Regex ScriptRegex();

    [GeneratedRegex("<style>(.*?)</style>", RegexOptions.Singleline, 1000)]
    private static partial Regex StyleRegex();

    [GeneratedRegex(@"<[^>]*\son[a-z]+=", RegexOptions.IgnoreCase, 1000)]
    private static partial Regex EventAttributeRegex();

    [GeneratedRegex("<a href=\"https://learn\\.microsoft\\.com/[A-Za-z0-9/._?=-]*\" target=\"_blank\" rel=\"noopener noreferrer\">", RegexOptions.None, 1000)]
    private static partial Regex DocumentationLinkRegex();

    [GeneratedRegex("href=\"(?!#)[^\"]*\"", RegexOptions.None, 1000)]
    private static partial Regex ExternalHrefRegex();

    [GeneratedRegex("\\sid=\"([^\"]*)\"", RegexOptions.None, 1000)]
    private static partial Regex IdRegex();

    [GeneratedRegex("href=\"#([^\"]*)\"", RegexOptions.None, 1000)]
    private static partial Regex InternalHrefRegex();

    [GeneratedRegex("aria-labelledby=\"([^\"]*)\"", RegexOptions.None, 1000)]
    private static partial Regex AriaLabelledByRegex();

    [GeneratedRegex("\\s(interestfor|popovertarget|commandfor)=\"([^\"]*)\"", RegexOptions.None, 1000)]
    private static partial Regex IdReferenceRegex();
}
