using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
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
public class SensitiveValueInvariantTests
{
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
            var type = resource["type"]!.GetValue<string>();
            var address = resource["address"]!.GetValue<string>();
            var change = resource["change"]!.AsObject();
            change["before_sensitive"] = MarkTopLevel(change["before"]);
            change["after_sensitive"] = MarkTopLevel(change["after"]);

            var plan = new JsonObject
            {
                ["format_version"] = "1.2",
                ["terraform_version"] = "1.14.0",
                ["resource_changes"] = new JsonArray(resource)
            };

            var markdown = Render(plan.ToJsonString());
            var body = markdown[(markdown.IndexOf("## Resource Changes", StringComparison.Ordinal) + 1)..];

            var values = new HashSet<string>(StringComparer.Ordinal);
            CollectValues(change["before"], type, values);
            CollectValues(change["after"], type, values);

            // Attribute names render as table row labels, and the import ID comes from the clear-text importing block.
            var attributeNames = new HashSet<string>(StringComparer.Ordinal);
            CollectPropertyNames(change["before"], attributeNames);
            CollectPropertyNames(change["after"], attributeNames);
            var importId = change["importing"]?["id"]?.GetValue<string>();

            var leaks = values
                .Where(value => value.Length >= 4
                    && !address.Contains(value, StringComparison.Ordinal)
                    && !type.Contains(value, StringComparison.Ordinal)
                    && value != importId
                    && !attributeNames.Any(name => name.Contains(value, StringComparison.Ordinal))
                    && value.ToLowerInvariant() is not ("true" or "false" or "null" or "none")
                    && (body.Contains(value, StringComparison.Ordinal) || body.Contains(WebUtility.HtmlEncode(value), StringComparison.Ordinal)))
                .Order(StringComparer.Ordinal)
                .ToList();

            if (leaks.Count > 0)
            {
                failures.Add($"{key}: {string.Join(", ", leaks)}");
            }
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty();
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
}
