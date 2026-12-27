using System;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Helpers;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;
using Oocx.TfPlan2Md.Reporting.Helpers;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Shared composition helpers for delegating changed header fields, modified block diffs,
/// and non-secret large variables from Azure DevOps custom renderers onto default resource rendering.
/// Related feature: docs/features/163-complete-attribute-rendering/specification.md.
/// </summary>
internal static class AzureDevOpsCompositionSupport
{
    /// <summary>
    /// Collects header attribute names that changed on update/replace or contain large values, so they
    /// render via the default attribute/large-value sections instead of a single-sided header paragraph. A sensitive
    /// header is compared on its raw values (docs/issues/167-rendering-fixes/analysis.md, scope D).
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="headerNames">Header field names managed by the custom renderer.</param>
    /// <returns>Set of header field names delegated to default rendering.</returns>
    internal static HashSet<string> GetDelegatedHeaderAttributes(ResourceChangeModel change, IReadOnlySet<string> headerNames)
    {
        var delegated = new HashSet<string>(StringComparer.Ordinal);
        var isTwoSided = IsUpdateOrReplace(change);

        foreach (var attribute in change.AttributeChanges)
        {
            if (!headerNames.Contains(attribute.Name))
            {
                continue;
            }

            if (attribute.IsLarge || (isTwoSided && AttributeChangeDetection.IsChanged(change, attribute)))
            {
                delegated.Add(attribute.Name);
            }
        }

        return delegated;
    }

    /// <summary>
    /// Determines whether a named block section can stay in a custom single-sided table rather than delegating
    /// to default Before/After diffs or <c>Large values</c>.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="blockName">Top-level JSON block array or object property name.</param>
    /// <returns><c>true</c> if the custom table covers the block cleanly; otherwise <c>false</c>.</returns>
    internal static bool CanRenderCustomBlock(ResourceChangeModel change, string blockName)
    {
        if (HasLargeDescendant(change, blockName))
        {
            return false;
        }

        return !IsUpdateOrReplace(change) || AreJsonPropertiesEqual(change.BeforeJson, change.AfterJson, blockName);
    }

    /// <summary>
    /// Collects non-secret <c>variable[...].value</c> paths classified as large so default rendering
    /// emits them under <c>Large values</c> while secret variables stay masked unless <c>--show-sensitive</c> is set.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="secretVariableNames">Names of secret variables on either side.</param>
    /// <returns>Set of exact attribute paths allowed to render in <c>Large values</c>.</returns>
    internal static HashSet<string> GetLargeNonSecretVariableValuePaths(
        ResourceChangeModel change,
        IReadOnlySet<string> secretVariableNames)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attribute in change.AttributeChanges)
        {
            if (!attribute.IsLarge
                || !MatchesBlockPath(attribute.Name, "variable")
                || !attribute.Name.EndsWith(".value", StringComparison.Ordinal))
            {
                continue;
            }

            if (change.ShowSensitive || !IsSecretVariableAttribute(attribute.Name, secretVariableNames, change.AfterJson, change.BeforeJson))
            {
                result.Add(attribute.Name);
            }
        }

        return result;
    }

    /// <summary>
    /// Determines whether <paramref name="path"/> equals <paramref name="blockName"/> or descends from it.
    /// </summary>
    /// <param name="path">Flattened attribute path.</param>
    /// <param name="blockName">Root block name.</param>
    /// <returns><c>true</c> if the path belongs to <paramref name="blockName"/>; otherwise <c>false</c>.</returns>
    internal static bool MatchesBlockPath(string path, string blockName)
        => string.Equals(path, blockName, StringComparison.Ordinal)
           || path.StartsWith(blockName + "[", StringComparison.Ordinal)
           || path.StartsWith(blockName + ".", StringComparison.Ordinal);

    /// <summary>
    /// Evaluates variable and secret_variable path exclusion so table-rendered variables are skipped while
    /// non-secret large <c>.value</c> attributes flow into <c>Large values</c>.
    /// </summary>
    /// <param name="path">Flattened attribute or named-element path.</param>
    /// <param name="largeNonSecretVariableValuePaths">Set of non-secret large variable value paths.</param>
    /// <returns><c>true</c> if <paramref name="path"/> is excluded; otherwise <c>false</c>.</returns>
    internal static bool ShouldExcludeVariablePath(string path, IReadOnlySet<string> largeNonSecretVariableValuePaths)
    {
        if (MatchesBlockPath(path, "secret_variable"))
        {
            return true;
        }

        return MatchesBlockPath(path, "variable") && !largeNonSecretVariableValuePaths.Contains(path);
    }

    /// <summary>
    /// Determines whether a resource change action represents update or replace.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <returns><c>true</c> for update or replace actions; otherwise <c>false</c>.</returns>
    internal static bool IsUpdateOrReplace(ResourceChangeModel change)
        => change.Action is TerraformActions.Update or TerraformActions.Replace or TerraformActions.ReplaceKeep;

    /// <summary>
    /// Checks whether any flattened attribute change at or under <paramref name="blockName"/> is classified as large.
    /// </summary>
    /// <param name="change">The resource change model.</param>
    /// <param name="blockName">Root block property name.</param>
    /// <returns><c>true</c> when any nested path is large; otherwise <c>false</c>.</returns>
    private static bool HasLargeDescendant(ResourceChangeModel change, string blockName)
    {
        foreach (var attribute in change.AttributeChanges)
        {
            if (attribute.IsLarge && MatchesBlockPath(attribute.Name, blockName))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Compares a named block property between before and after states, treating missing properties and empty containers identically.
    /// </summary>
    /// <param name="beforeState">Before-state JSON payload.</param>
    /// <param name="afterState">After-state JSON payload.</param>
    /// <param name="propertyName">Block property name.</param>
    /// <returns><c>true</c> when both states have equivalent content; otherwise <c>false</c>.</returns>
    private static bool AreJsonPropertiesEqual(object? beforeState, object? afterState, string propertyName)
    {
        var hasBefore = TryGetJsonProperty(beforeState, propertyName, out var beforeProp);
        var hasAfter = TryGetJsonProperty(afterState, propertyName, out var afterProp);

        if (!hasBefore && !hasAfter)
        {
            return true;
        }

        if (!hasBefore)
        {
            return IsEmptyJsonValue(afterProp);
        }

        if (!hasAfter)
        {
            return IsEmptyJsonValue(beforeProp);
        }

        return JsonElement.DeepEquals(beforeProp, afterProp);
    }

    /// <summary>
    /// Reads a property from a boxed <see cref="JsonElement"/> object.
    /// </summary>
    /// <param name="state">State object to inspect.</param>
    /// <param name="propertyName">Property name.</param>
    /// <param name="value">Resolved JSON property value.</param>
    /// <returns><c>true</c> if found; otherwise <c>false</c>.</returns>
    private static bool TryGetJsonProperty(object? state, string propertyName, out JsonElement value)
    {
        if (state is JsonElement element
            && element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out value))
        {
            return true;
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Determines whether a JSON element is null, undefined, or an empty container.
    /// </summary>
    /// <param name="value">JSON element to test.</param>
    /// <returns><c>true</c> when empty; otherwise <c>false</c>.</returns>
    private static bool IsEmptyJsonValue(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => true,
            JsonValueKind.Array => value.GetArrayLength() == 0,
            JsonValueKind.Object => !value.EnumerateObject().MoveNext(),
            _ => false
        };

    /// <summary>
    /// Checks whether a flattened <c>variable[...]</c> path maps to a secret variable name or <c>is_secret = true</c> item.
    /// </summary>
    /// <param name="attributePath">The flattened variable path.</param>
    /// <param name="secretVariableNames">Names of the variables that are secret in the given states.</param>
    /// <param name="states">The states in which the variable may be secret, for a path that names it by position.</param>
    /// <returns><c>true</c> when the referenced variable is secret; otherwise <c>false</c>.</returns>
    internal static bool IsSecretVariableAttribute(
        string attributePath,
        IReadOnlySet<string> secretVariableNames,
        params object?[] states)
    {
        // A matched variable has a path like variable["NAME"].value; the name is read from the path, so that groups with
        // many secret variables stay fast.
        const string namedPrefix = "variable[\"";
        var nameEnd = attributePath.LastIndexOf("\"].", StringComparison.Ordinal);
        if (attributePath.StartsWith(namedPrefix, StringComparison.Ordinal)
            && nameEnd >= namedPrefix.Length
            && TerraformKeyPath.TryUnescapeKey(attributePath[namedPrefix.Length..nameEnd], out var name))
        {
            return secretVariableNames.Contains(name);
        }

        const string indexPrefix = "variable[";
        if (attributePath.StartsWith(indexPrefix, StringComparison.Ordinal))
        {
            var relIdx = attributePath.AsSpan(indexPrefix.Length).IndexOf(']');
            if (relIdx > 0 && int.TryParse(attributePath.AsSpan(indexPrefix.Length, relIdx), out var idx))
            {
                return Array.Exists(states, state => IsIndexedVariableSecret(state, idx, secretVariableNames));
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether a numeric-indexed item inside <c>variable</c> on one side is secret.
    /// </summary>
    /// <param name="state">State JSON payload.</param>
    /// <param name="index">Array index.</param>
    /// <param name="secretVariableNames">Known secret variable names across both states.</param>
    /// <returns><c>true</c> if the item is secret; otherwise <c>false</c>.</returns>
    private static bool IsIndexedVariableSecret(object? state, int index, IReadOnlySet<string> secretVariableNames)
    {
        if (!TryGetJsonProperty(state, "variable", out var arr)
            || arr.ValueKind != JsonValueKind.Array
            || index < 0
            || index >= arr.GetArrayLength())
        {
            return false;
        }

        var item = arr[index];
        if (item.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (item.TryGetProperty("is_secret", out var isSecretProp) && isSecretProp.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        return item.TryGetProperty("name", out var nameProp)
            && nameProp.ValueKind == JsonValueKind.String
            && nameProp.GetString() is { } name
            && secretVariableNames.Contains(name);
    }
}
