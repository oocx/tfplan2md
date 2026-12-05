using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Oocx.TfPlan2Md.CLI;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Documented suppression reasons allowed by the Task 6 attribute completeness invariant.
/// Any missing leaf not covered by one of these rules fails the invariant.
/// Related feature: docs/features/163-complete-attribute-rendering/design.md.
/// </summary>
internal enum SuppressionRule
{
    /// <summary>Attribute leaf is identical in before and after on update/replace when unchanged values are hidden.</summary>
    UnchangedOnUpdateOrReplace,

    /// <summary>Attribute leaf is JSON null, empty collection/object without unknown marker, or empty string.</summary>
    NullOrEmpty,

    /// <summary>Attribute leaf is flagged sensitive in before_sensitive or after_sensitive (or provider schema secret).</summary>
    SensitiveMasked,

    /// <summary>Attribute leaf is flagged unknown after apply (including computed output suppression on create).</summary>
    UnknownAfterApplyOverride,

    /// <summary>Attribute leaf differs only in Azure Resource ID casing when case-only filtering is active.</summary>
    AzureIdCaseOnlyDiff,

    /// <summary>Child foreign-key link attribute intentionally omitted when nested under its parent resource.</summary>
    ParentChildForeignKeyLink,

    /// <summary>Documented Feature 158 >5 FQDN truncation on classic firewall application rules.</summary>
    ClassicFirewallAppFqdnTruncation
}

/// <summary>
/// Represents a single flattened leaf entry in a Terraform resource change state tree.
/// </summary>
internal sealed record JsonLeafEntry(
    string Path,
    JsonValueKind Kind,
    string Value,
    bool IsBeforeSide,
    bool IsSensitive,
    bool IsUnknown,
    JsonElement Element,
    string? CanonicalNamedPath);

/// <summary>
/// Describes an unexpected missing leaf detected by the completeness invariant.
/// </summary>
internal sealed record MissingLeafFailure(
    string PlanName,
    string ResourceAddress,
    string ResourceType,
    string Path,
    string Side,
    string Value);

/// <summary>
/// Helper utilities for flattening Terraform plan JSON trees, normalizing rendered markdown,
/// and checking the documented attribute completeness suppression rules.
/// </summary>
internal static partial class AttributeCompletenessTestSupport
{
    private static readonly Dictionary<string, string> KnownMappingByPlanFile = new(StringComparer.OrdinalIgnoreCase)
    {
        ["azuredevops-long-principal-mapping-plan.json"] = "azdo-long-principal-mapping.json",
        ["azuredevops-group-members-plan.json"] = "azdo-mapping.json",
        ["azure-display-enhancements.json"] = "azure-mappings-extended.json",
        ["role-assignment-conditions-plan.json"] = "role-assignment-conditions-principals.json",
        ["outputs-with-azure-ids-plan.json"] = "outputs-principals.json"
    };

    private static readonly Dictionary<string, string> ParentChildForeignKeysByResourceType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["azurerm_subnet"] = "virtual_network_name",
        ["azurerm_route"] = "route_table_name",
        ["azurerm_network_security_rule"] = "network_security_group_name",
        ["azuread_group_member"] = "group_object_id",
        ["azuredevops_group_membership"] = "group",
        ["azuredevops_team_members"] = "team_id",
        ["azuredevops_team_administrators"] = "team_id"
    };

    /// <summary>
    /// Enumerates all valid Terraform plan JSON files under <c>TestData</c> paired with any test mapping file.
    /// </summary>
    internal static IEnumerable<(string PlanPath, string PlanName, TerraformPlan Plan, string? MappingPath)> LoadValidTestPlans()
    {
        var testDataDir = Path.GetFullPath("TestData");
        var parser = new TerraformPlanParser();
        var files = Directory.GetFiles(testDataDir, "*.json");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);
            if (fileName.Equals("unsupported-version-plan.json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var json = File.ReadAllText(file);
            if (!json.Contains("\"resource_changes\"", StringComparison.Ordinal))
            {
                continue;
            }

            TerraformPlan plan;
            try
            {
                plan = parser.Parse(json);
            }
            catch (TerraformPlanParseException)
            {
                continue;
            }

            if (plan?.ResourceChanges is null || plan.ResourceChanges.Count == 0)
            {
                continue;
            }

            var mappingPath = KnownMappingByPlanFile.TryGetValue(fileName, out var mappingName)
                ? Path.Combine(testDataDir, mappingName)
                : null;

            yield return (file, fileName, plan, mappingPath);
        }
    }

    /// <summary>
    /// Renders a plan using the production <see cref="CompositionRoot"/> CLI pipeline.
    /// </summary>
    internal static (ReportModel Model, string Markdown, AzureMappingFileResult? Mappings) RenderWithCliPipeline(
        TerraformPlan plan,
        string? mappingPath,
        params string[] extraArgs)
    {
        var args = new List<string>(extraArgs);
        if (mappingPath is not null)
        {
            args.Add("--principal-mapping");
            args.Add(mappingPath);
        }

        args.Add("plan.json");

        var cliOptions = CliParser.Parse([.. args]);
        var services = new CompositionRoot(cliOptions).ComposeServices();
        var model = services.ModelBuilder.Build(plan);
        var markdown = services.Renderer.Render(model);
        var mappings = mappingPath is null ? null : AzureMappingFileLoader.Load(mappingPath, diagnosticContext: null);
        return (model, markdown, mappings);
    }

    /// <summary>
    /// Checks all planned resource changes in <paramref name="plan"/> against rendered <paramref name="markdown"/>.
    /// </summary>
    internal static List<MissingLeafFailure> FindUnexpectedMissingLeaves(
        string planName,
        TerraformPlan plan,
        ReportModel model,
        string markdown,
        AzureMappingFileResult? mappings,
        bool showUnchangedValues,
        bool showSensitive = false,
        bool ignoreAzureIdCaseChanges = true)
    {
        var failures = new List<MissingLeafFailure>();
        var rawDecodedMarkdown = NormalizeDecodedMarkdown(markdown);
        var normalizedMarkdown = rawDecodedMarkdown
            .Replace("<br/>", "\n", StringComparison.OrdinalIgnoreCase)
            .Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase);
        var collapsedMarkdown = WhitespaceCollapseRegex().Replace(normalizedMarkdown, " ");
        var renderedAddresses = CollectRenderedAndMergedAddresses(model);

        foreach (var rc in plan.ResourceChanges)
        {
            if (IsSkippedNonDisplayedResource(rc, renderedAddresses, ignoreAzureIdCaseChanges))
            {
                continue;
            }

            var action = ResolveAction(rc.Change.Actions);
            var isUpdateOrReplace = action is TerraformActions.Update or TerraformActions.Replace;
            var beforeLeaves = FlattenJsonLeaves(rc.Change.Before, rc.Change.BeforeSensitive, null, isBeforeSide: true);
            var afterLeaves = FlattenJsonLeaves(rc.Change.After, rc.Change.AfterSensitive, rc.Change.AfterUnknown, isBeforeSide: false);
            var beforeLookup = BuildPathLookup(beforeLeaves);
            var afterLookup = BuildPathLookup(afterLeaves);

            // Check only active Terraform state sides: Create renders after; Delete/Forget renders before.
            if (action is not TerraformActions.Create)
            {
                foreach (var leaf in beforeLeaves)
                {
                    var counterparty = FindCounterparty(leaf, afterLookup);
                    if (!IsLeafAccountedFor(
                            rc,
                            leaf,
                            counterparty,
                            isUpdateOrReplace,
                            showUnchangedValues,
                            showSensitive,
                            ignoreAzureIdCaseChanges,
                            mappings,
                            rawDecodedMarkdown,
                            normalizedMarkdown,
                            collapsedMarkdown))
                    {
                        failures.Add(new MissingLeafFailure(planName, rc.Address, rc.Type, leaf.Path, "before", leaf.Value));
                    }
                }
            }

            if (action is not (TerraformActions.Delete or TerraformActions.Forget))
            {
                foreach (var leaf in afterLeaves)
                {
                    var counterparty = FindCounterparty(leaf, beforeLookup);
                    if (!IsLeafAccountedFor(
                            rc,
                            leaf,
                            counterparty,
                            isUpdateOrReplace,
                            showUnchangedValues,
                            showSensitive,
                            ignoreAzureIdCaseChanges,
                            mappings,
                            rawDecodedMarkdown,
                            normalizedMarkdown,
                            collapsedMarkdown))
                    {
                        failures.Add(new MissingLeafFailure(planName, rc.Address, rc.Type, leaf.Path, "after", leaf.Value));
                    }
                }
            }
        }

        return failures;
    }

    /// <summary>
    /// Flattens a JSON tree into leaf entries while propagating sensitivity and after-unknown flags.
    /// </summary>
    internal static List<JsonLeafEntry> FlattenJsonLeaves(
        object? rootState,
        object? sensitiveState,
        object? unknownState,
        bool isBeforeSide)
    {
        var results = new List<JsonLeafEntry>();
        if (rootState is not JsonElement root || root.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return results;
        }

        var sensitiveRoot = sensitiveState is JsonElement s ? s : (JsonElement?)null;
        var unknownRoot = unknownState is JsonElement u ? u : (JsonElement?)null;
        TraverseJson(string.Empty, null, root, sensitiveRoot, unknownRoot, inheritedSensitive: false, inheritedUnknown: false, isBeforeSide, results);
        return results;
    }

    private static void TraverseJson(
        string path,
        string? canonicalPath,
        JsonElement element,
        JsonElement? sensitive,
        JsonElement? unknown,
        bool inheritedSensitive,
        bool inheritedUnknown,
        bool isBeforeSide,
        List<JsonLeafEntry> results)
    {
        var isSensitive = inheritedSensitive || (sensitive is { ValueKind: JsonValueKind.True });
        var isUnknown = inheritedUnknown || (unknown is { ValueKind: JsonValueKind.True });

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (!element.EnumerateObject().Any())
                {
                    if (!string.IsNullOrEmpty(path))
                    {
                        results.Add(new JsonLeafEntry(path, JsonValueKind.Object, "{}", isBeforeSide, isSensitive, isUnknown, element, canonicalPath));
                    }

                    return;
                }

                foreach (var prop in element.EnumerateObject())
                {
                    // Skip literal dotted keys intentionally shadowed by a nested object of the same flat path
                    // (Feature 146 negative precedence test in docs/features/146-generic-resource-review-clarity).
                    if (HasNestedShadowProperty(element, prop.Name))
                    {
                        continue;
                    }

                    var childPath = string.IsNullOrEmpty(path) ? prop.Name : $"{path}.{prop.Name}";
                    var childCanonical = canonicalPath is null ? null : $"{canonicalPath}.{prop.Name}";
                    var childSensitive = TryGetProperty(sensitive, prop.Name);
                    var childUnknown = TryGetProperty(unknown, prop.Name);
                    TraverseJson(childPath, childCanonical, prop.Value, childSensitive, childUnknown, isSensitive, isUnknown, isBeforeSide, results);
                }

                break;

            case JsonValueKind.Array:
                var count = element.GetArrayLength();
                if (count == 0)
                {
                    if (!string.IsNullOrEmpty(path))
                    {
                        results.Add(new JsonLeafEntry(path, JsonValueKind.Array, "[]", isBeforeSide, isSensitive, isUnknown, element, canonicalPath));
                    }

                    return;
                }

                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    var childPath = $"{path}[{index}]";
                    var childCanonical = ResolveCanonicalArrayElementPath(canonicalPath ?? path, item, index);
                    var childSensitive = TryGetIndex(sensitive, index);
                    var childUnknown = TryGetIndex(unknown, index);
                    TraverseJson(childPath, childCanonical, item, childSensitive, childUnknown, isSensitive, isUnknown, isBeforeSide, results);
                    index++;
                }

                break;

            default:
                var rawText = element.ValueKind switch
                {
                    JsonValueKind.String => element.GetString() ?? string.Empty,
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                    _ => element.GetRawText()
                };
                results.Add(new JsonLeafEntry(path, element.ValueKind, rawText, isBeforeSide, isSensitive, isUnknown, element, canonicalPath));
                break;
        }
    }

    private static bool HasNestedShadowProperty(JsonElement obj, string dottedPropertyName)
    {
        var dotIndex = dottedPropertyName.IndexOf('.', StringComparison.Ordinal);
        if (dotIndex <= 0)
        {
            return false;
        }

        var head = dottedPropertyName[..dotIndex];
        var tail = dottedPropertyName[(dotIndex + 1)..];
        return obj.TryGetProperty(head, out var nested)
            && nested.ValueKind == JsonValueKind.Object
            && nested.TryGetProperty(tail, out _);
    }

    private static string ResolveCanonicalArrayElementPath(string baseArrayPath, JsonElement item, int index)
    {
        if (item.ValueKind == JsonValueKind.Object
            && item.TryGetProperty("name", out var nameProp)
            && nameProp.ValueKind == JsonValueKind.String)
        {
            return $"{baseArrayPath}[name={nameProp.GetString()}]";
        }

        return $"{baseArrayPath}[{index}]";
    }

    private static JsonElement? TryGetProperty(JsonElement? parent, string propertyName)
    {
        if (parent is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(propertyName, out var child))
        {
            return child;
        }

        return null;
    }

    private static JsonElement? TryGetIndex(JsonElement? parent, int index)
    {
        if (parent is { ValueKind: JsonValueKind.Array } arr && index < arr.GetArrayLength())
        {
            return arr[index];
        }

        return null;
    }

    private static (Dictionary<string, JsonLeafEntry> ByPath, Dictionary<string, JsonLeafEntry> ByCanonicalPath) BuildPathLookup(List<JsonLeafEntry> leaves)
    {
        var byPath = new Dictionary<string, JsonLeafEntry>(StringComparer.Ordinal);
        var byCanonical = new Dictionary<string, JsonLeafEntry>(StringComparer.Ordinal);
        foreach (var leaf in leaves)
        {
            byPath.TryAdd(leaf.Path, leaf);
            if (!string.IsNullOrEmpty(leaf.CanonicalNamedPath))
            {
                byCanonical.TryAdd(leaf.CanonicalNamedPath, leaf);
            }
        }

        return (byPath, byCanonical);
    }

    private static JsonLeafEntry? FindCounterparty(
        JsonLeafEntry leaf,
        (Dictionary<string, JsonLeafEntry> ByPath, Dictionary<string, JsonLeafEntry> ByCanonicalPath) lookup)
    {
        if (!string.IsNullOrEmpty(leaf.CanonicalNamedPath)
            && lookup.ByCanonicalPath.TryGetValue(leaf.CanonicalNamedPath, out var namedMatch))
        {
            return namedMatch;
        }

        return lookup.ByPath.GetValueOrDefault(leaf.Path);
    }

    private static HashSet<string> CollectRenderedAndMergedAddresses(ReportModel model)
    {
        var addresses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var change in model.Changes)
        {
            addresses.Add(change.Address);
            foreach (var group in change.ChildResourceGroups)
            {
                foreach (var address in group.Rows
                    .Where(row => !string.IsNullOrWhiteSpace(row.OriginalResourceAddress))
                    .Select(row => row.OriginalResourceAddress!))
                {
                    addresses.Add(address);
                }

                foreach (var address in group.HiddenUnchangedRows
                    .Where(row => !string.IsNullOrWhiteSpace(row.OriginalResourceAddress))
                    .Select(row => row.OriginalResourceAddress!))
                {
                    addresses.Add(address);
                }
            }
        }

        return addresses;
    }

    private static bool IsSkippedNonDisplayedResource(ResourceChange rc, HashSet<string> renderedAddresses, bool ignoreAzureIdCaseChanges)
    {
        if (renderedAddresses.Contains(rc.Address))
        {
            return false;
        }

        var action = ResolveAction(rc.Change.Actions);
        if (action is TerraformActions.NoOp or "read")
        {
            return true;
        }

        // DisplayFilteringStage also filters update/unknown resources whose every before/after difference
        // was unchanged or Azure ID case-only when --ignore-azure-id-case-changes is active.
        if (ignoreAzureIdCaseChanges && action is TerraformActions.Update or TerraformActions.Unknown)
        {
            var beforeFlat = JsonFlattener.ConvertToFlatDictionary(rc.Change.Before);
            var afterFlat = JsonFlattener.ConvertToFlatDictionary(rc.Change.After);
            if (beforeFlat.Count == afterFlat.Count)
            {
                return beforeFlat.All(kvp =>
                    afterFlat.TryGetValue(kvp.Key, out var afterVal)
                    && (string.Equals(kvp.Value, afterVal, StringComparison.Ordinal)
                        || (AzureScopeParser.IsAzureResourceId(kvp.Value)
                            && string.Equals(kvp.Value, afterVal, StringComparison.OrdinalIgnoreCase))));
            }
        }

        return false;
    }

    private static string ResolveAction(IReadOnlyList<string> actions)
    {
        if (actions.Count == 2 && actions.Contains("delete", StringComparer.OrdinalIgnoreCase) && actions.Contains("create", StringComparer.OrdinalIgnoreCase))
        {
            return TerraformActions.Replace;
        }

        return actions.Count > 0 ? actions[0] : TerraformActions.Unknown;
    }

    private static string NormalizeDecodedMarkdown(string markdown)
    {
        // Strip inline diff span and code tags, decode entities, and unescape markdown punctuation
        // while keeping <br> and <b> literal tokens intact for exact value checks.
        var withoutSpanAndCodeTags = InlineWrapperTagRegex().Replace(markdown, string.Empty);
        var decoded = WebUtility.HtmlDecode(withoutSpanAndCodeTags);
        return decoded
            .Replace("\u00A0", " ", StringComparison.Ordinal)
            .Replace("\\\\", "\\", StringComparison.Ordinal)
            .Replace("\\|", "|", StringComparison.Ordinal)
            .Replace("\\`", "`", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WhitespaceCollapseRegex();

    [GeneratedRegex(@"</?(?:span|code)\b[^>]*>", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InlineWrapperTagRegex();
}
