using System.Collections.Generic;
using System.Text.Json;

namespace Oocx.TfPlan2Md.CodeAnalysis;

/// <summary>
/// Reads SARIF runs to extract tool metadata and findings.
/// Related feature: docs/features/056-static-analysis-integration/specification.md.
/// </summary>
internal static class SarifRunReader
{
    /// <summary>
    /// Parses a SARIF run entry and populates tool metadata and findings.
    /// </summary>
    /// <param name="run">The SARIF run element.</param>
    /// <param name="tools">The tool metadata list to populate.</param>
    /// <param name="findings">The findings list to populate.</param>
    /// <exception cref="JsonException">Thrown when the run entry is structurally invalid SARIF.</exception>
    internal static void ParseRun(JsonElement run, List<CodeAnalysisTool> tools, List<CodeAnalysisFinding> findings)
    {
        if (run.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Invalid SARIF run: run entry must be a JSON object.");
        }

        if (!TryGetDriver(run, out var driver))
        {
            throw new JsonException("Invalid SARIF run: missing or invalid 'tool.driver' object.");
        }

        var toolName = SarifJsonReader.GetString(driver, "name");
        var toolVersion = SarifJsonReader.GetString(driver, "semanticVersion") ?? SarifJsonReader.GetString(driver, "version");

        if (!string.IsNullOrWhiteSpace(toolName))
        {
            tools.Add(new CodeAnalysisTool { Name = toolName, Version = toolVersion });
        }

        var rules = SarifRuleMetadata.ParseRules(driver);
        var helpByRuleId = SarifRuleMetadata.BuildHelpIndex(rules);
        var defaultLevelByRuleId = SarifRuleMetadata.BuildDefaultLevelIndex(rules);

        if (!run.TryGetProperty("results", out var resultsElement))
        {
            return;
        }

        if (resultsElement.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Invalid SARIF run: 'results' property must be an array.");
        }

        foreach (var result in resultsElement.EnumerateArray())
        {
            if (result.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("Invalid SARIF result: result entry must be a JSON object.");
            }

            findings.Add(SarifResultReader.ParseFinding(result, toolName, rules, helpByRuleId, defaultLevelByRuleId));
        }
    }

    /// <summary>
    /// Attempts to get the SARIF tool driver element from a run.
    /// </summary>
    /// <param name="run">The SARIF run element.</param>
    /// <param name="driver">The extracted tool driver element.</param>
    /// <returns><c>true</c> when the driver object is available; otherwise <c>false</c>.</returns>
    private static bool TryGetDriver(JsonElement run, out JsonElement driver)
    {
        if (run.TryGetProperty("tool", out var toolElement)
            && toolElement.ValueKind == JsonValueKind.Object
            && toolElement.TryGetProperty("driver", out var driverElement)
            && driverElement.ValueKind == JsonValueKind.Object)
        {
            driver = driverElement;
            return true;
        }

        driver = default;
        return false;
    }
}
