using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.CodeAnalysis;

/// <summary>
/// Reads SARIF result entries into code analysis findings.
/// Related feature: docs/features/056-static-analysis-integration/specification.md.
/// </summary>
internal static class SarifResultReader
{
    /// <summary>
    /// Parses a SARIF result into a code analysis finding.
    /// </summary>
    /// <param name="result">The SARIF result element.</param>
    /// <param name="toolName">The tool name for the current run.</param>
    /// <param name="rules">The rule metadata list for the run.</param>
    /// <param name="helpByRuleId">Lookup of rule IDs to help URIs.</param>
    /// <param name="defaultLevelByRuleId">Optional lookup of rule IDs to rule default SARIF levels.</param>
    /// <returns>The parsed code analysis finding.</returns>
    internal static CodeAnalysisFinding ParseFinding(
        JsonElement result,
        string? toolName,
        List<SarifRuleMetadata> rules,
        Dictionary<string, string?> helpByRuleId,
        Dictionary<string, string?>? defaultLevelByRuleId = null)
    {
        var ruleIndex = SarifJsonReader.GetOptionalInt(result, "ruleIndex");
        var ruleId = SarifJsonReader.GetString(result, "ruleId") ?? GetRuleIdFromIndex(rules, ruleIndex);
        var helpUri = SarifJsonReader.GetString(result, "helpUri") ?? GetHelpUriFromRules(ruleId, ruleIndex, rules, helpByRuleId);
        var explicitLevel = SarifJsonReader.GetString(result, "level");
        var kind = SarifJsonReader.GetString(result, "kind");
        var level = ResolveResultLevel(explicitLevel, kind, ruleId, ruleIndex, rules, defaultLevelByRuleId);

        return new CodeAnalysisFinding
        {
            ToolName = toolName,
            RuleId = ruleId,
            Message = GetMessageText(result),
            Level = level,
            SecuritySeverity = SarifJsonReader.GetOptionalDoubleFromProperties(result, "security-severity"),
            Rank = SarifJsonReader.GetOptionalDouble(result, "rank") ?? SarifJsonReader.GetOptionalDoubleFromProperties(result, "rank"),
            HelpUri = helpUri,
            Locations = ParseLocations(result)
        };
    }

    /// <summary>
    /// Extracts logical locations from a SARIF result.
    /// </summary>
    /// <param name="result">The SARIF result element.</param>
    /// <returns>The list of logical locations.</returns>
    private static List<CodeAnalysisLocation> ParseLocations(JsonElement result)
    {
        if (!result.TryGetProperty("locations", out var locationsElement) || locationsElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var locations = new List<CodeAnalysisLocation>();
        foreach (var location in locationsElement.EnumerateArray())
        {
            var (artifactUri, startLine, startColumn, endLine, endColumn) = ReadPhysicalLocation(location);
            if (!location.TryGetProperty("logicalLocations", out var logicalLocations) || logicalLocations.ValueKind != JsonValueKind.Array)
            {
                if (!string.IsNullOrWhiteSpace(artifactUri) || startLine is not null || startColumn is not null)
                {
                    locations.Add(new CodeAnalysisLocation
                    {
                        FullyQualifiedName = null,
                        ArtifactUri = artifactUri,
                        StartLine = startLine,
                        StartColumn = startColumn,
                        EndLine = endLine,
                        EndColumn = endColumn
                    });
                }

                continue;
            }

            foreach (var logicalLocation in logicalLocations.EnumerateArray())
            {
                var fullyQualifiedName = SarifJsonReader.GetString(logicalLocation, "fullyQualifiedName")
                    ?? SarifJsonReader.GetString(logicalLocation, "name");
                if (string.IsNullOrWhiteSpace(fullyQualifiedName))
                {
                    continue;
                }

                locations.Add(new CodeAnalysisLocation
                {
                    FullyQualifiedName = fullyQualifiedName,
                    ArtifactUri = artifactUri,
                    StartLine = startLine,
                    StartColumn = startColumn,
                    EndLine = endLine,
                    EndColumn = endColumn
                });
            }
        }

        return locations;
    }

    /// <summary>
    /// Reads physical location metadata from a SARIF location.
    /// </summary>
    /// <param name="location">The SARIF location element.</param>
    /// <returns>The parsed artifact URI and region coordinates.</returns>
    private static (string? ArtifactUri, int? StartLine, int? StartColumn, int? EndLine, int? EndColumn) ReadPhysicalLocation(
        JsonElement location)
    {
        if (!location.TryGetProperty("physicalLocation", out var physicalLocation) || physicalLocation.ValueKind != JsonValueKind.Object)
        {
            return (null, null, null, null, null);
        }

        string? artifactUri = null;
        if (physicalLocation.TryGetProperty("artifactLocation", out var artifactLocation)
            && artifactLocation.ValueKind == JsonValueKind.Object)
        {
            artifactUri = SarifJsonReader.GetString(artifactLocation, "uri");
        }

        int? startLine = null;
        int? startColumn = null;
        int? endLine = null;
        int? endColumn = null;
        if (physicalLocation.TryGetProperty("region", out var region) && region.ValueKind == JsonValueKind.Object)
        {
            startLine = SarifJsonReader.GetOptionalInt(region, "startLine");
            startColumn = SarifJsonReader.GetOptionalInt(region, "startColumn");
            endLine = SarifJsonReader.GetOptionalInt(region, "endLine");
            endColumn = SarifJsonReader.GetOptionalInt(region, "endColumn");
        }

        return (artifactUri, startLine, startColumn, endLine, endColumn);
    }

    /// <summary>
    /// Reads the SARIF message text, falling back to markdown when needed.
    /// </summary>
    /// <param name="result">The SARIF result element.</param>
    /// <returns>The message text, or an empty string when unavailable.</returns>
    private static string GetMessageText(JsonElement result)
    {
        if (!result.TryGetProperty("message", out var messageElement) || messageElement.ValueKind != JsonValueKind.Object)
        {
            return string.Empty;
        }

        var text = SarifJsonReader.GetString(messageElement, "text") ?? SarifJsonReader.GetString(messageElement, "markdown");
        return text ?? string.Empty;
    }

    /// <summary>
    /// Gets a rule ID from a rule index if available.
    /// </summary>
    /// <param name="rules">The rule metadata list.</param>
    /// <param name="ruleIndex">The rule index.</param>
    /// <returns>The rule ID, or <c>null</c> when unavailable.</returns>
    private static string? GetRuleIdFromIndex(List<SarifRuleMetadata> rules, int? ruleIndex)
    {
        if (ruleIndex is null || ruleIndex < 0 || ruleIndex >= rules.Count)
        {
            return null;
        }

        return rules[ruleIndex.Value].Id;
    }

    /// <summary>
    /// Gets the help URI for a rule using rule metadata lookups.
    /// </summary>
    /// <param name="ruleId">The rule identifier.</param>
    /// <param name="ruleIndex">The rule index.</param>
    /// <param name="rules">The rule metadata list.</param>
    /// <param name="helpByRuleId">Lookup of rule IDs to help URIs.</param>
    /// <returns>The help URI, or <c>null</c> when unavailable.</returns>
    private static string? GetHelpUriFromRules(
        string? ruleId,
        int? ruleIndex,
        List<SarifRuleMetadata> rules,
        Dictionary<string, string?> helpByRuleId)
    {
        if (!string.IsNullOrWhiteSpace(ruleId) && helpByRuleId.TryGetValue(ruleId, out var helpUri))
        {
            return helpUri;
        }

        if (ruleIndex is null || ruleIndex < 0 || ruleIndex >= rules.Count)
        {
            return null;
        }

        return rules[ruleIndex.Value].HelpUri;
    }

    /// <summary>
    /// Resolves the effective SARIF level for a result while honoring <c>result.kind</c> semantics.
    /// </summary>
    /// <param name="explicitLevel">The explicit <c>result.level</c>, if provided.</param>
    /// <param name="kind">The <c>result.kind</c>, if provided.</param>
    /// <param name="ruleId">The rule identifier.</param>
    /// <param name="ruleIndex">The rule index.</param>
    /// <param name="rules">The rule metadata list.</param>
    /// <param name="defaultLevelByRuleId">Optional lookup of rule IDs to default levels.</param>
    /// <returns>The resolved SARIF level.</returns>
    private static string? ResolveResultLevel(
        string? explicitLevel,
        string? kind,
        string? ruleId,
        int? ruleIndex,
        List<SarifRuleMetadata> rules,
        Dictionary<string, string?>? defaultLevelByRuleId)
    {
        if (!string.IsNullOrWhiteSpace(explicitLevel))
        {
            return explicitLevel;
        }

        // SARIF 2.1.0 section 3.27.10 applies rule defaults only to fail results; other kinds default to none.
        if (!string.IsNullOrWhiteSpace(kind) && !string.Equals(kind, "fail", StringComparison.OrdinalIgnoreCase))
        {
            return "none";
        }

        return GetDefaultLevelFromRules(ruleId, ruleIndex, rules, defaultLevelByRuleId);
    }

    /// <summary>
    /// Resolves the rule's <c>defaultConfiguration.level</c> by <paramref name="ruleIndex"/> or <paramref name="ruleId"/>.
    /// </summary>
    /// <param name="ruleId">The rule identifier.</param>
    /// <param name="ruleIndex">The rule index.</param>
    /// <param name="rules">The rule metadata list.</param>
    /// <param name="defaultLevelByRuleId">Optional lookup of rule IDs to default levels.</param>
    /// <returns>The resolved default level, or <c>null</c> when unavailable.</returns>
    private static string? GetDefaultLevelFromRules(
        string? ruleId,
        int? ruleIndex,
        List<SarifRuleMetadata> rules,
        Dictionary<string, string?>? defaultLevelByRuleId)
    {
        if (ruleIndex is >= 0 && ruleIndex < rules.Count && !string.IsNullOrWhiteSpace(rules[ruleIndex.Value].DefaultLevel))
        {
            return rules[ruleIndex.Value].DefaultLevel;
        }

        if (string.IsNullOrWhiteSpace(ruleId))
        {
            return null;
        }

        if (defaultLevelByRuleId is not null)
        {
            return defaultLevelByRuleId.TryGetValue(ruleId, out var defaultLevel) && !string.IsNullOrWhiteSpace(defaultLevel)
                ? defaultLevel
                : null;
        }

        foreach (var rule in rules)
        {
            if (string.Equals(rule.Id, ruleId, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(rule.DefaultLevel))
            {
                return rule.DefaultLevel;
            }
        }

        return null;
    }
}
