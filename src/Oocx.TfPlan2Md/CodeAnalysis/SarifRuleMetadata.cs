using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.CodeAnalysis;

/// <summary>
/// Represents SARIF rule metadata needed for findings mapping.
/// Related feature: docs/features/056-static-analysis-integration/specification.md.
/// </summary>
/// <param name="Id">The rule identifier.</param>
/// <param name="HelpUri">The help URI for the rule.</param>
/// <param name="DefaultLevel">The default SARIF level configured on the rule, if present.</param>
internal sealed record SarifRuleMetadata(string? Id, string? HelpUri, string? DefaultLevel = null)
{
    /// <summary>
    /// Parses SARIF rules from the tool driver element.
    /// </summary>
    /// <param name="driver">The SARIF tool driver element.</param>
    /// <returns>The list of rule metadata.</returns>
    internal static List<SarifRuleMetadata> ParseRules(JsonElement driver)
    {
        if (!driver.TryGetProperty("rules", out var rulesElement) || rulesElement.ValueKind == JsonValueKind.Null)
        {
            return [];
        }

        if (rulesElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Invalid SARIF driver: 'rules' property must be an array.");
        }

        var rules = new List<SarifRuleMetadata>();
        foreach (var rule in rulesElement.EnumerateArray())
        {
            if (rule.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("Invalid SARIF rule: rule entry must be a JSON object.");
            }

            string? defaultLevel = null;
            if (rule.TryGetProperty("defaultConfiguration", out var defaultConfiguration)
                && defaultConfiguration.ValueKind == JsonValueKind.Object)
            {
                defaultLevel = SarifJsonReader.GetString(defaultConfiguration, "level");
            }

            rules.Add(new SarifRuleMetadata(
                SarifJsonReader.GetString(rule, "id"),
                SarifJsonReader.GetString(rule, "helpUri"),
                defaultLevel));
        }

        return rules;
    }

    /// <summary>
    /// Builds a lookup of rule IDs to help URIs.
    /// </summary>
    /// <param name="rules">The rule metadata list.</param>
    /// <returns>A dictionary of rule IDs to help URIs.</returns>
    internal static Dictionary<string, string?> BuildHelpIndex(List<SarifRuleMetadata> rules)
        => BuildRulePropertyIndex(rules, static rule => rule.HelpUri);

    /// <summary>
    /// Builds a lookup of rule IDs to rule default levels.
    /// </summary>
    /// <param name="rules">The rule metadata list.</param>
    /// <returns>A dictionary of rule IDs to default SARIF levels.</returns>
    internal static Dictionary<string, string?> BuildDefaultLevelIndex(List<SarifRuleMetadata> rules)
        => BuildRulePropertyIndex(rules, static rule => rule.DefaultLevel);

    /// <summary>
    /// Builds a first-wins lookup dictionary from rule ID to a selected rule property.
    /// </summary>
    /// <param name="rules">The rule metadata list.</param>
    /// <param name="selector">Selector extracting the desired property from each rule.</param>
    /// <returns>A dictionary keyed by non-whitespace rule identifier.</returns>
    private static Dictionary<string, string?> BuildRulePropertyIndex(
        List<SarifRuleMetadata> rules,
        Func<SarifRuleMetadata, string?> selector)
    {
        var lookup = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Id))
            {
                continue;
            }

            lookup.TryAdd(rule.Id, selector(rule));
        }

        return lookup;
    }
}
