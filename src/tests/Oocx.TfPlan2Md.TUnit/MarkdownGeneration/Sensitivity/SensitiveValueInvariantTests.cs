using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Invariant over every resource type and action found in the TestData plans: when every top-level attribute is marked
/// sensitive on both sides, no raw state value may appear in the rendered resource changes (D7). This is the audit's
/// <c>sweep.py</c> check as a test, so a new provider renderer that reads raw state without the sensitivity maps fails it.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D).
/// </summary>
public partial class SensitiveValueInvariantTests
{
    /// <summary>
    /// Forms an unresolved internal sensitive-value token can take in a report: raw private-use delimiters, HTML entities,
    /// and the JSON escapes a compact JSON value writes (code review round 4, blocker). None may reach the output.
    /// </summary>
    internal static readonly string[] TokenMarkers =
    [
        "\uE000", "\uE001", "uE000", "uE001", "ue000", "ue001", "&#xE000;", "&#xE001;", "&#57344;", "&#57345;"
    ];

    /// <summary>
    /// Structure lines a sensitive value removes by design: a sensitive role assignment condition shows only its
    /// <c>(sensitive)</c> verdict, without the analysis tables (docs/features/159-abac-condition-display/specification.md, P7).
    /// </summary>
    private static readonly HashSet<string> MaskedByDesign = new(StringComparer.Ordinal)
    {
        "| Action | Allowed roles | Allowed principal types | Allowed principals |",
        "| Referenced ID | Resolved as |",

        // A masked identifier is never resolved, so it adds no identifier legend (feature 147).
        "| Name | ID | Source |"
    };

    /// <summary>
    /// Types whose view already needs non-sensitive values on <c>main</c>: rule collection groups match collections by
    /// name, and a sensitive collection name cannot be matched (docs/features/158-name-matched-object-lists/design.md),
    /// so such a group renders in the attribute table. This change adds no fallback here.
    /// </summary>
    private static readonly HashSet<string> NameMatchedTypes = new(StringComparer.Ordinal)
    {
        "azurerm_firewall_policy_rule_collection_group"
    };

    /// <summary>Azure DevOps types whose non-secret variables stay visible under a whole-set mark (Maintainer decision 2).</summary>
    private static readonly HashSet<string> WholeSetVariableTypes = new(StringComparer.Ordinal)
    {
        "azuredevops_variable_group",
        "azuredevops_build_definition"
    };

    /// <summary>
    /// Verifies that no raw value of a fully sensitive resource appears in the report, for every resource type and action
    /// in the TestData plans.
    /// </summary>
    [Test]
    public void AllResourceTypes_EveryTopLevelAttributeSensitive_RenderNoRawValue()
    {
        var failures = new List<string>();
        foreach (var (key, resource) in CollectResourcesByTypeAndAction())
        {
            var leaks = FindLeaks(SinglePlan(resource), [resource]);
            if (leaks.Count > 0)
            {
                failures.Add($"{key}: {string.Join(", ", leaks)}");
            }
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that nested list sensitivity marks mask all descendant leaves (including nested lists of lists,
    /// object-wrapped nested lists, and dotted properties inside nested lists) across create, update, and delete
    /// actions and all render targets while keeping unmarked sibling values visible (Issue 169 F1).
    /// </summary>
    [Test]
    [Arguments("azuredevops")]
    [Arguments("github")]
    [Arguments("bitbucket")]
    public void NestedLists_SensitiveOuterOrInnerDimension_MasksDescendantsAndKeepsSiblingsVisible(string renderTarget)
    {
        const string state = """{"input":[["REVIEW_CANARY"],["visible_sibling"]],"obj":{"input":[["OBJ_CANARY"],["obj_ok"]]},"a":[[{"b":"DOTTED_CANARY"}]]}""";
        const string marks = """{"input":[true,[]],"obj":{"input":[true,[]]},"a":true}""";

        var createReport = Render(Plan("null_resource", "registry.terraform.io/hashicorp/null", ["create"], null, state, "false", marks), "--render-target", renderTarget);
        var deleteReport = Render(Plan("null_resource", "registry.terraform.io/hashicorp/null", ["delete"], state, null, marks, "false"), "--render-target", renderTarget);
        var updateReport = Render(
            Plan(
                "null_resource",
                "registry.terraform.io/hashicorp/null",
                ["update"],
                """{"input":[["OLD_CANARY"],["visible_sibling"]],"obj":{"input":[["OLD_OBJ_CANARY"],["obj_ok"]]},"a":[[{"b":"OLD_DOTTED_CANARY"}]]}""",
                state,
                marks,
                marks),
            "--render-target",
            renderTarget);

        foreach (var report in new[] { createReport, deleteReport, updateReport })
        {
            report.Should().NotContain("REVIEW_CANARY");
            report.Should().NotContain("OLD_CANARY");
            report.Should().NotContain("OBJ_CANARY");
            report.Should().NotContain("OLD_OBJ_CANARY");
            report.Should().NotContain("DOTTED_CANARY");
            report.Should().NotContain("OLD_DOTTED_CANARY");
            report.Should().Contain("(sensitive)");
        }

        createReport.Should().Contain("visible_sibling").And.Contain("obj_ok");
        deleteReport.Should().Contain("visible_sibling").And.Contain("obj_ok");
    }

    /// <summary>
    /// Verifies that no raw value appears when every resource of a TestData plan is fully sensitive. Whole plans exercise
    /// parent-child merging, so masked inline lists and masked separate children (for example subnets in their virtual
    /// network) are covered too (code review round 3, major 3).
    /// </summary>
    [Test]
    public void AllTestDataPlans_EveryTopLevelAttributeSensitive_RenderNoRawValue()
    {
        var failures = new List<string>();
        foreach (var (file, plan) in CollectPlans())
        {
            var resources = ((JsonArray)plan["resource_changes"]!).OfType<JsonObject>().ToList();
            var leaks = FindLeaks(plan, resources);
            if (leaks.Count > 0)
            {
                failures.Add($"{file}: {string.Join(", ", leaks)}");
            }
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty();
    }

    /// <summary>
    /// Verifies that masking keeps every customized view: a fully sensitive resource renders the same headings and table
    /// columns as the same resource without sensitivity marks, so provider tables, child tables and header tables stay in
    /// place and only the values show as <c>(sensitive)</c> (Maintainer decision 4).
    /// </summary>
    [Test]
    public void AllResourceTypes_EveryTopLevelAttributeSensitive_KeepsCustomizedView()
    {
        var failures = new List<string>();
        foreach (var (key, resource) in CollectResourcesByTypeAndAction())
        {
            if (NameMatchedTypes.Contains(resource["type"]!.GetValue<string>()))
            {
                continue;
            }

            var unmarked = (JsonObject)resource.DeepClone();
            var plainMarkdown = Render(SinglePlan(unmarked, markSensitive: false).ToJsonString());
            if (!plainMarkdown.Contains("## Resource Changes", StringComparison.Ordinal))
            {
                // Filtered without marks (for example Azure ID casing only), so there is no view to compare.
                continue;
            }

            var masked = Structure(Render(SinglePlan(resource, markSensitive: true).ToJsonString()));
            var plain = Structure(plainMarkdown);
            var missing = plain.Except(masked).Except(MaskedByDesign).ToList();
            if (missing.Count > 0)
            {
                failures.Add($"{key}: {string.Join(" / ", missing)}");
            }
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty();
    }

    /// <summary>
    /// Marks every top-level attribute of <paramref name="resources"/> sensitive, renders <paramref name="plan"/>, and
    /// returns the raw state values that the report shows more often than a report of the same plan with neutral values.
    /// </summary>
    /// <remarks>
    /// The neutral render tells template text (for example the "Build Definition" label) apart from a leaked value
    /// "Build": a value leaks only when the masked report contains it more often than the neutral one.
    /// </remarks>
    private static List<string> FindLeaks(JsonObject plan, IReadOnlyList<JsonObject> resources)
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        var attributeNames = new HashSet<string>(StringComparer.Ordinal);
        var addresses = new List<string>();
        foreach (var resource in resources)
        {
            var type = resource["type"]!.GetValue<string>();
            var change = resource["change"]!.AsObject();
            change["before_sensitive"] = MarkTopLevel(change["before"]);
            change["after_sensitive"] = MarkTopLevel(change["after"]);
            CollectValues(change["before"], type, values);
            CollectValues(change["after"], type, values);
            CollectPropertyNames(change["before"], attributeNames);
            CollectPropertyNames(change["after"], attributeNames);
            addresses.Add(resource["address"]!.GetValue<string>());
            addresses.Add(type);
            if (change["importing"]?["id"]?.GetValue<string>() is { } importId)
            {
                addresses.Add(importId);
            }
        }

        var body = ResourceChanges(Render(plan.ToJsonString()));
        var neutral = ResourceChanges(Render(Neutralize(plan).ToJsonString()));
        var unresolvedTokens = TokenMarkers
            .Where(marker => body.Contains(marker, StringComparison.Ordinal))
            .Select(marker => $"unresolved token marker '{marker}'");

        return values
            .Where(value => value.Length >= 4
                && !addresses.Any(address => address.Contains(value, StringComparison.Ordinal))
                && !attributeNames.Any(name => name.Contains(value, StringComparison.Ordinal))
                && value.ToLowerInvariant() is not ("true" or "false" or "null" or "none")
                && Occurrences(body, value) > Occurrences(neutral, value))
            .Order(StringComparer.Ordinal)
            .Concat(unresolvedTokens)
            .ToList();
    }

    /// <summary>
    /// Counts the occurrences of a value in a report, raw or HTML-encoded.
    /// </summary>
    private static int Occurrences(string report, string value)
    {
        var encoded = WebUtility.HtmlEncode(value);
        var count = report.Split(value).Length - 1;
        return encoded == value ? count : count + report.Split(encoded).Length - 1;
    }

    /// <summary>
    /// Returns the part of a report from its resource changes on.
    /// </summary>
    private static string ResourceChanges(string markdown)
        => markdown[(markdown.IndexOf("## Resource Changes", StringComparison.Ordinal) + 1)..];

    /// <summary>
    /// Returns a copy of a plan whose state strings and numbers are replaced by neutral values that occur nowhere else.
    /// Equal values get the same neutral value, so the neutral plan changes exactly the attributes the plan changes and
    /// views that move changed attributes (header lines, tag badges) render the same layout.
    /// </summary>
    private static JsonObject Neutralize(JsonObject plan)
    {
        var copy = (JsonObject)plan.DeepClone();
        var neutral = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var resource in ((JsonArray)copy["resource_changes"]!).OfType<JsonObject>())
        {
            var change = resource["change"]!.AsObject();
            NeutralizeChildren(change, "before", neutral);
            NeutralizeChildren(change, "after", neutral);
        }

        return copy;
    }

    /// <summary>
    /// Replaces every string and number leaf beneath <c>parent[key]</c> with a neutral value, in place.
    /// </summary>
    private static void NeutralizeChildren(JsonObject parent, string key, Dictionary<string, string> neutral)
    {
        switch (parent[key])
        {
            case JsonObject obj:
                foreach (var name in obj.Select(property => property.Key).ToList())
                {
                    NeutralizeChildren(obj, name, neutral);
                }

                break;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonObject or JsonArray)
                    {
                        var holder = new JsonObject { ["item"] = array[i]!.DeepClone() };
                        NeutralizeChildren(holder, "item", neutral);
                        array[i] = holder["item"]!.DeepClone();
                    }
                    else if (array[i] is JsonValue { } item && item.GetValueKind() is JsonValueKind.String or JsonValueKind.Number)
                    {
                        array[i] = JsonValue.Create(NeutralValue(item, neutral));
                    }
                }

                break;
            case JsonValue value when value.GetValueKind() is JsonValueKind.String or JsonValueKind.Number:
                parent[key] = JsonValue.Create(NeutralValue(value, neutral));
                break;
        }
    }

    /// <summary>
    /// Returns the neutral value for a state leaf, the same one for equal leaves.
    /// </summary>
    private static string NeutralValue(JsonValue value, Dictionary<string, string> neutral)
    {
        var raw = value.ToJsonString();
        if (!neutral.TryGetValue(raw, out var replacement))
        {
            replacement = $"zq{neutral.Count}x";
            neutral[raw] = replacement;
        }

        return replacement;
    }

    /// <summary>
    /// Builds a one-resource plan.
    /// </summary>
    private static JsonObject SinglePlan(JsonObject resource, bool markSensitive = false)
    {
        if (markSensitive)
        {
            var change = resource["change"]!.AsObject();
            change["before_sensitive"] = MarkTopLevel(change["before"]);
            change["after_sensitive"] = MarkTopLevel(change["after"]);
        }

        return new JsonObject
        {
            ["format_version"] = "1.2",
            ["terraform_version"] = "1.14.0",
            ["resource_changes"] = new JsonArray(resource)
        };
    }

    /// <summary>
    /// Returns the headings and table header rows of a report, which name the sections and columns of every view.
    /// </summary>
    private static HashSet<string> Structure(string markdown)
    {
        var lines = ResourceChanges(markdown).Split('\n');
        var structure = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < lines.Length; i++)
        {
            // Large values sections and their bold labels depend on value length, which masking changes.
            if (lines[i].StartsWith('#') && !lines[i].Contains("Large values", StringComparison.Ordinal) && !lines[i].StartsWith("##### **", StringComparison.Ordinal))
            {
                structure.Add(CodeSpanRegex().Replace(lines[i], "`…`"));
            }
            else if (i + 1 < lines.Length && lines[i].StartsWith('|') && lines[i + 1].StartsWith("| -", StringComparison.Ordinal))
            {
                structure.Add(lines[i]);
            }
        }

        return structure;
    }

    /// <summary>
    /// Collects every TestData plan with resource changes.
    /// </summary>
    private static IEnumerable<(string File, JsonObject Plan)> CollectPlans()
    {
        foreach (var file in Directory.EnumerateFiles("TestData", "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            JsonNode? root;
            try
            {
                root = JsonNode.Parse(File.ReadAllText(file));
            }
            catch (JsonException)
            {
                continue;
            }

            if (root is JsonObject plan && plan["resource_changes"] is JsonArray { Count: > 0 })
            {
                yield return (file, plan);
            }
        }
    }

    /// <summary>
    /// Collects the first resource change of each (type, actions) pair across all TestData plans, skipping no-op and read.
    /// </summary>
    private static IEnumerable<(string Key, JsonObject Resource)> CollectResourcesByTypeAndAction()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles("TestData", "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            JsonNode? root;
            try
            {
                root = JsonNode.Parse(File.ReadAllText(file));
            }
            catch (JsonException)
            {
                continue;
            }

            if (root is not JsonObject planObject || planObject["resource_changes"] is not JsonArray resources)
            {
                continue;
            }

            foreach (var resource in resources.OfType<JsonObject>())
            {
                var actions = resource["change"]?["actions"]?.AsArray().Select(action => action!.GetValue<string>()).ToList() ?? [];
                if (actions is ["no-op"] or ["read"])
                {
                    continue;
                }

                var key = $"{resource["type"]!.GetValue<string>()} {string.Join("-", actions)}";
                if (seen.Add(key))
                {
                    yield return (key, resource.DeepClone().AsObject());
                }
            }
        }
    }

    /// <summary>
    /// Marks every top-level attribute of a state object as sensitive, as Terraform does for sensitive attributes.
    /// </summary>
    private static JsonNode MarkTopLevel(JsonNode? state)
    {
        if (state is not JsonObject stateObject)
        {
            return JsonValue.Create(false);
        }

        var marks = new JsonObject();
        foreach (var property in stateObject)
        {
            marks[property.Key] = true;
        }

        return marks;
    }

    /// <summary>
    /// Collects the string and number leaves of a state. For Azure DevOps variable lists only secret values are collected,
    /// because non-secret variables stay visible under a whole-set mark (Maintainer decision 2).
    /// </summary>
    private static void CollectValues(JsonNode? state, string type, HashSet<string> values)
    {
        if (state is not JsonObject stateObject)
        {
            return;
        }

        foreach (var property in stateObject)
        {
            if (WholeSetVariableTypes.Contains(type) && property.Key is "variable" or "secret_variable")
            {
                CollectSecretVariableValues(property.Value, property.Key == "secret_variable", values);
                continue;
            }

            CollectLeaves(property.Value, values);
        }
    }

    /// <summary>
    /// Collects <c>secret_value</c> of every variable and <c>value</c> of secret variables.
    /// </summary>
    private static void CollectSecretVariableValues(JsonNode? variables, bool listIsSecret, HashSet<string> values)
    {
        foreach (var variable in (variables as JsonArray ?? []).OfType<JsonObject>())
        {
            CollectLeaves(variable["secret_value"], values);
            if (listIsSecret || variable["is_secret"]?.GetValueKind() == JsonValueKind.True)
            {
                CollectLeaves(variable["value"], values);
            }
        }
    }

    /// <summary>
    /// Collects every property name beneath a node.
    /// </summary>
    private static void CollectPropertyNames(JsonNode? node, HashSet<string> names)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var property in obj)
                {
                    names.Add(property.Key);
                    CollectPropertyNames(property.Value, names);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    CollectPropertyNames(item, names);
                }

                break;
        }
    }

    /// <summary>
    /// Collects every string and number leaf beneath a node.
    /// </summary>
    private static void CollectLeaves(JsonNode? node, HashSet<string> values)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var property in obj)
                {
                    CollectLeaves(property.Value, values);
                }

                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    CollectLeaves(item, values);
                }

                break;
            case JsonValue value when value.GetValueKind() is JsonValueKind.String:
                values.Add(value.GetValue<string>());
                break;
            case JsonValue value when value.GetValueKind() is JsonValueKind.Number:
                values.Add(value.ToJsonString());
                break;
        }
    }

    /// <summary>
    /// Matches an inline code span, whose content is a value.
    /// </summary>
    [GeneratedRegex("`[^`]*`", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CodeSpanRegex();
}
