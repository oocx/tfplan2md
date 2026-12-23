using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Tests.HtmlGeneration;
using TUnit.Core;
using static Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity.SensitiveRenderTestSupport;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration.Sensitivity;

/// <summary>
/// Invariant over every resource type in the TestData plans: a value that is marked sensitive in one state only is not
/// shown when every list of the resource changes its order. Terraform marks values by position, while the report finds
/// list elements by name or value, so a view that reads the marks by position shows the value. It holds for both formats.
/// Related issue: docs/issues/173-markdown-sensitive-leaks/analysis.md.
/// </summary>
public class MovedValueInvariantTests
{
    /// <summary>The value that must not appear in a report.</summary>
    private const string Marker = "SENTINEL-173-MOVED";

    /// <summary>The value of the state without marks when the two values differ.</summary>
    private const string Public = "PUBLIC-173-OTHER";

    /// <summary>
    /// Verifies the invariant for every string attribute of every resource type, marked before or after the change.
    /// </summary>
    /// <param name="markedBefore">Whether the value is marked in the state before the change, or in the one after it.</param>
    /// <param name="sameValue">Whether both states have the same value.</param>
    /// <param name="html">Whether the HTML report is checked instead of the markdown report.</param>
    [Test]
    [Arguments(true, false, false)]
    [Arguments(false, false, false)]
    [Arguments(false, true, false)]
    [Arguments(true, false, true)]
    [Arguments(false, false, true)]
    [Arguments(false, true, true)]
    public void AllResourceTypes_ValueMarkedInOneState_HidesOnlyThatValueWhenListsAreReordered(bool markedBefore, bool sameValue, bool html)
    {
        var failures = new ConcurrentBag<string>();
        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 4) };
        Parallel.ForEach(CollectCases(), options, testCase =>
        {
            var marked = testCase.State.DeepClone();
            Set(marked, testCase.Path, 0, Marker);
            var other = Reorder(marked, testCase.Path, string.Empty)!;
            if (!sameValue)
            {
                other = JsonNode.Parse(other.ToJsonString().Replace(Marker, Public, StringComparison.Ordinal))!;
            }

            var (before, after) = markedBefore ? (marked, other) : (other, marked);
            var marks = Marks(testCase.Path, 0).ToJsonString();
            string PlanWith(string beforeMarks, string afterMarks)
                => Plan(testCase.Type, testCase.Provider, ["update"], before.ToJsonString(), after.ToJsonString(), beforeMarks, afterMarks);

            string Report(string plan) => html
                ? HtmlTestSupport.Render(new TerraformPlanParser().Parse(plan), mappingPath: null, "--show-unchanged-values").Html
                : Render(plan, "--show-unchanged-values");
            var report = Report(PlanWith(markedBefore ? marks : "{}", markedBefore ? "{}" : marks));
            if (report.Contains(Marker, StringComparison.Ordinal))
            {
                failures.Add($"shown: {testCase.Type}: {string.Join('.', testCase.Path)}");
            }

            if (!sameValue
                && !report.Contains(Public, StringComparison.Ordinal)
                && Report(PlanWith("{}", "{}")).Contains(Public, StringComparison.Ordinal))
            {
                failures.Add($"hidden without need: {testCase.Type}: {string.Join('.', testCase.Path)}");
            }
        });

        string.Join(Environment.NewLine, failures.Order(StringComparer.Ordinal)).Should().BeEmpty();
    }

    /// <summary>
    /// Collects every attribute path of every resource type once. List items appear as <c>[]</c> in a path, and the test
    /// marks the value in the first item of each list.
    /// </summary>
    private static List<Case> CollectCases()
    {
        var cases = new Dictionary<string, Case>(StringComparer.Ordinal);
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

            foreach (var resource in ((root as JsonObject)?["resource_changes"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var type = resource["type"]!.GetValue<string>();
                var provider = resource["provider_name"]?.GetValue<string>() ?? "registry.terraform.io/acme/foo";
                foreach (var state in new[] { resource["change"]?["before"], resource["change"]?["after"] }.OfType<JsonObject>())
                {
                    foreach (var path in Paths(state, []))
                    {
                        cases.TryAdd($"{type}:{string.Join('.', path)}", new Case(type, provider, state, path));
                    }
                }
            }
        }

        return [.. cases.Values];
    }

    /// <summary>
    /// Returns the paths of the string values that lie in the first item of each list around them. Entries of a plain text
    /// list are left out: the Maintainer decided that each state masks only its own marked entries
    /// (docs/features/148-compact-collection-diffs/specification.md, "Sensitive Values in Collections", rule 3).
    /// </summary>
    private static IEnumerable<string[]> Paths(JsonNode? node, string[] path) => node switch
    {
        JsonObject obj => obj.SelectMany(property => Paths(property.Value, [.. path, property.Key])),
        JsonArray { Count: > 0 } array when array[0] is JsonObject or JsonArray => Paths(array[0], [.. path, "[]"]),
        JsonValue value when value.GetValueKind() == JsonValueKind.String && value.GetValue<string>().Length > 0 => [path],
        _ => []
    };

    /// <summary>
    /// Replaces the value at a path.
    /// </summary>
    private static void Set(JsonNode node, string[] path, int depth, string value)
    {
        var isLast = depth == path.Length - 1;
        if (node is JsonArray array)
        {
            if (isLast)
            {
                array[0] = value;
            }
            else
            {
                Set(array[0]!, path, depth + 1, value);
            }
        }
        else if (isLast)
        {
            node[path[depth]] = value;
        }
        else
        {
            Set(node[path[depth]]!, path, depth + 1, value);
        }
    }

    /// <summary>
    /// Builds the marks for the value at a path.
    /// </summary>
    private static JsonNode Marks(string[] path, int depth)
    {
        if (depth == path.Length)
        {
            return JsonValue.Create(true);
        }

        var inner = Marks(path, depth + 1);
        return path[depth] == "[]" ? new JsonArray(inner) : new JsonObject { [path[depth]] = inner };
    }

    /// <summary>
    /// Copies a state with a new item in front of every list and the items in reverse order, and with a change in every
    /// list item, so that reports show the items as changed. The marked value and the names stay as they are.
    /// </summary>
    private static JsonNode? Reorder(JsonNode? node, string[] markedPath, string path)
    {
        switch (node)
        {
            case JsonObject obj:
                var copy = new JsonObject();
                foreach (var (name, value) in obj)
                {
                    copy[name] = Reorder(value, markedPath, $"{path}.{name}");
                }

                return copy;
            case JsonArray array:
                var items = array.Select(item => Reorder(item, markedPath, $"{path}.[]")).Reverse().ToList();
                if (items is [JsonObject single])
                {
                    var added = (JsonObject)single.DeepClone();
                    foreach (var name in added.Where(property => property.Value is JsonValue value && value.GetValueKind() == JsonValueKind.String).Select(property => property.Key).ToList())
                    {
                        added[name] = $"added-{path}";
                    }

                    // A nested value would otherwise be in the plan twice, once without any mark.
                    foreach (var name in added.Where(property => property.Value is JsonObject or JsonArray).Select(property => property.Key).ToList())
                    {
                        added.Remove(name);
                    }

                    items.Insert(0, added);
                }
                else if (items is [JsonValue])
                {
                    items.Insert(0, JsonValue.Create($"added-{path}"));
                }

                return new JsonArray([.. items]);
            case JsonValue value when path.Contains("[]", StringComparison.Ordinal)
                && value.GetValueKind() == JsonValueKind.String
                && value.GetValue<string>() != Marker
                && !path.EndsWith(".name", StringComparison.Ordinal)
                && !path.EndsWith("[]", StringComparison.Ordinal):
                return value.GetValue<string>() + "-changed";
            default:
                return node?.DeepClone();
        }
    }

    /// <summary>
    /// One attribute of one resource type.
    /// </summary>
    private sealed record Case(string Type, string Provider, JsonObject State, string[] Path);
}
