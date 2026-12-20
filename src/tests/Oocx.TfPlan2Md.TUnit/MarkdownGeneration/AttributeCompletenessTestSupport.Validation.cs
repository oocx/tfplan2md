using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Text.Json;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Platforms.Azure;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Tests.MarkdownGeneration;

/// <summary>
/// Semantic normalization and explicit 9-rule suppression checking for <see cref="AttributeCompletenessTestSupport"/>.
/// </summary>
internal static partial class AttributeCompletenessTestSupport
{
    private static bool IsLeafAccountedFor(
        ResourceChange resource,
        JsonLeafEntry leaf,
        JsonLeafEntry? counterparty,
        bool isUpdateOrReplace,
        bool isMergedComposite,
        bool showUnchangedValues,
        bool showSensitive,
        bool ignoreAzureIdCaseChanges,
        AzureMappingFileResult? mappings,
        string rawDecodedMarkdown,
        string normalizedMarkdown,
        string collapsedMarkdown)
    {
        if (TryMatchSuppressionRule(
                resource,
                leaf,
                counterparty,
                isUpdateOrReplace,
                isMergedComposite,
                showUnchangedValues,
                showSensitive,
                ignoreAzureIdCaseChanges,
                out _))
        {
            return true;
        }

        return IsValuePresentInMarkdown(resource, leaf, mappings, rawDecodedMarkdown, normalizedMarkdown, collapsedMarkdown);
    }

    /// <summary>
    /// Evaluates the 9 documented suppression rules strictly. Never returns true without matching a named rule.
    /// </summary>
    internal static bool TryMatchSuppressionRule(
        ResourceChange resource,
        JsonLeafEntry leaf,
        JsonLeafEntry? counterparty,
        bool isUpdateOrReplace,
        bool isMergedComposite,
        bool showUnchangedValues,
        bool showSensitive,
        bool ignoreAzureIdCaseChanges,
        out SuppressionRule? matchedRule)
    {
        // Rule 3: Null or empty leaf without unknown marker
        if (leaf.Kind is JsonValueKind.Null or JsonValueKind.Undefined
            || (!leaf.IsUnknown && (leaf.Value.Length == 0 || leaf.Value is "{}" or "[]")))
        {
            matchedRule = SuppressionRule.NullOrEmpty;
            return true;
        }

        // Rule 4: Sensitive masked leaf flagged explicitly in before_sensitive / after_sensitive
        if (!showSensitive && leaf.IsSensitive)
        {
            matchedRule = SuppressionRule.SensitiveMasked;
            return true;
        }

        // Rule 5: Implicit AzDO provider schema secret attribute masked even without sensitivity markers
        if (!showSensitive && IsImplicitlySensitiveAzdoField(resource.Type, leaf.Path))
        {
            matchedRule = SuppressionRule.ImplicitProviderSecretField;
            return true;
        }

        // Rule 6: Unknown after apply (including azapi_resource.output suppressed on create/replace)
        if (leaf.IsUnknown
            || (!leaf.IsBeforeSide
                && string.Equals(resource.Type, "azapi_resource", StringComparison.OrdinalIgnoreCase)
                && leaf.Path.StartsWith("output", StringComparison.OrdinalIgnoreCase)
                && IsPropertyUnknown(resource.Change.AfterUnknown, "output")))
        {
            matchedRule = SuppressionRule.UnknownAfterApplyOverride;
            return true;
        }

        // Rule 1: Unchanged on update, replace, or import with populated prior state when unchanged values are hidden
        var action = ResolveAction(resource.Change.Actions);
        if (!showUnchangedValues
            && (isUpdateOrReplace || (action == TerraformActions.Create && resource.Change.Importing is not null))
            && counterparty is not null
            && string.Equals(leaf.Value, counterparty.Value, StringComparison.Ordinal)
            && leaf.Kind == counterparty.Kind)
        {
            matchedRule = SuppressionRule.UnchangedOnUpdateOrReplace;
            return true;
        }

        // Rule 2: Unchanged no-op parent wrapper with merged children or merged no-op child when unchanged values are hidden (#679)
        if (!showUnchangedValues
            && isMergedComposite
            && action == TerraformActions.NoOp
            && counterparty is not null
            && string.Equals(leaf.Value, counterparty.Value, StringComparison.Ordinal)
            && leaf.Kind == counterparty.Kind)
        {
            matchedRule = SuppressionRule.UnchangedNoOpParentOrChild;
            return true;
        }

        // Rule 7: Case-only Azure Resource ID difference when --ignore-azure-id-case-changes is active
        if (ignoreAzureIdCaseChanges
            && isUpdateOrReplace
            && counterparty is not null
            && AzureScopeParser.IsAzureResourceId(leaf.Value)
            && string.Equals(leaf.Value, counterparty.Value, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(leaf.Value, counterparty.Value, StringComparison.Ordinal))
        {
            matchedRule = SuppressionRule.AzureIdCaseOnlyDiff;
            return true;
        }

        // Rule 8: Parent-child foreign key link redundant when nested under parent
        if (IsParentChildForeignKeyPath(resource.Type, leaf.Path))
        {
            matchedRule = SuppressionRule.ParentChildForeignKeyLink;
            return true;
        }

        // Rule 9: Classic firewall application rule >5 target_fqdns truncation
        if (string.Equals(resource.Type, "azurerm_firewall_application_rule_collection", StringComparison.OrdinalIgnoreCase)
            && TryGetArrayElementIndex(leaf.Path, ".target_fqdns[", out var fqdnIndex)
            && fqdnIndex >= 5)
        {
            matchedRule = SuppressionRule.ClassicFirewallAppFqdnTruncation;
            return true;
        }

        matchedRule = null;
        return false;
    }

    private static bool IsImplicitlySensitiveAzdoField(string resourceType, string path)
    {
        if (string.Equals(resourceType, "azuredevops_variable_group", StringComparison.OrdinalIgnoreCase)
            && path.StartsWith("secret_variable[", StringComparison.OrdinalIgnoreCase)
            && path.EndsWith("].value", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return string.Equals(resourceType, "azuredevops_build_definition", StringComparison.OrdinalIgnoreCase)
            && path.StartsWith("variable[", StringComparison.OrdinalIgnoreCase)
            && path.EndsWith("].secret_value", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPropertyUnknown(object? afterUnknown, string propertyName)
    {
        if (afterUnknown is not JsonElement elem || elem.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        return elem.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.True;
    }

    private static bool IsParentChildForeignKeyPath(string resourceType, string path)
    {
        if (ParentChildForeignKeysByResourceType.TryGetValue(resourceType, out var fkName)
            && string.Equals(path, fkName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if ((resourceType.StartsWith("azurerm_dns_", StringComparison.OrdinalIgnoreCase)
             || resourceType.StartsWith("azurerm_private_dns_", StringComparison.OrdinalIgnoreCase))
            && resourceType.EndsWith("_record", StringComparison.OrdinalIgnoreCase)
            && string.Equals(path, "zone_name", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static bool TryGetArrayElementIndex(string path, string marker, out int index)
    {
        index = -1;
        var pos = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (pos < 0)
        {
            return false;
        }

        var start = pos + marker.Length;
        var end = path.AsSpan(start).IndexOf(']');
        if (end <= 0)
        {
            return false;
        }

        return int.TryParse(path.AsSpan(start, end), out index);
    }

    private static bool IsValuePresentInMarkdown(
        ResourceChange resource,
        JsonLeafEntry leaf,
        AzureMappingFileResult? mappings,
        string rawDecodedMarkdown,
        string normalizedMarkdown,
        string collapsedMarkdown)
    {
        var value = leaf.Value;
        if (rawDecodedMarkdown.Contains(value, StringComparison.Ordinal)
            || ContainsIgnoreCaseIfBoolOrProtocol(leaf, value, normalizedMarkdown, collapsedMarkdown))
        {
            return true;
        }

        if (value.Contains('\n', StringComparison.Ordinal) || value.Contains('\r', StringComparison.Ordinal))
        {
            var lines = value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var hasLine = false;
            var allLinesPresent = true;
            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                hasLine = true;
                var collapsedLine = WhitespaceCollapseRegex().Replace(line, " ");
                if (!normalizedMarkdown.Contains(line, StringComparison.Ordinal)
                    && !collapsedMarkdown.Contains(collapsedLine, StringComparison.Ordinal))
                {
                    allLinesPresent = false;
                    break;
                }
            }

            if (hasLine && allLinesPresent)
            {
                return true;
            }
        }

        // Documented semantic transforms for Azure Resource IDs:
        // verify the target scope's primary identifier (resource name, RG name, subscription ID, or MG name)
        // rather than letting a shared parent subscription/RG hide a dropped leaf resource ID.
        if (AzureScopeParser.IsAzureResourceId(value))
        {
            var scope = AzureScopeParser.Parse(value);
            if (!string.IsNullOrWhiteSpace(scope.Name) && normalizedMarkdown.Contains(scope.Name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(scope.SummaryName) && normalizedMarkdown.Contains(scope.SummaryName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        if (value.Contains("/roleDefinitions/", StringComparison.OrdinalIgnoreCase))
        {
            var roleInfo = AzureRoleDefinitionResolver.CreateBuiltIn().GetRoleDefinition(value, roleDefinitionName: null);
            if (!string.IsNullOrWhiteSpace(roleInfo.Name) && normalizedMarkdown.Contains(roleInfo.Name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // Documented semantic transforms for mapped principals / entities / AzDO IDs
        if (mappings is not null && IsMappedValuePresent(value, mappings, normalizedMarkdown))
        {
            return true;
        }

        // NSG wildcard * renders as ✳️
        if (value == "*" && normalizedMarkdown.Contains('✳', StringComparison.Ordinal))
        {
            return true;
        }

        // DNS record type inferred from resource type when absent or uppercase
        if (resource.Type.Contains("dns_", StringComparison.OrdinalIgnoreCase) && normalizedMarkdown.Contains(value.Trim('"'), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static bool ContainsIgnoreCaseIfBoolOrProtocol(
        JsonLeafEntry leaf,
        string value,
        string normalizedMarkdown,
        string collapsedMarkdown)
    {
        if (normalizedMarkdown.Contains(value, StringComparison.Ordinal))
        {
            return true;
        }

        var collapsedValue = WhitespaceCollapseRegex().Replace(value.Trim(), " ");
        if (collapsedValue.Length > 0 && collapsedMarkdown.Contains(collapsedValue, StringComparison.Ordinal))
        {
            return true;
        }

        if (leaf.Kind is JsonValueKind.True or JsonValueKind.False)
        {
            return normalizedMarkdown.Contains(value, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(value, "tcp", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "udp", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "icmp", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "any", StringComparison.OrdinalIgnoreCase))
        {
            return normalizedMarkdown.Contains(value, StringComparison.OrdinalIgnoreCase);
        }

        if (leaf.Kind == JsonValueKind.Number && decimal.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var numericValue))
        {
            var normalizedNumber = numericValue.ToString("G29", System.Globalization.CultureInfo.InvariantCulture);
            return normalizedMarkdown.Contains(normalizedNumber, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool IsMappedValuePresent(string key, AzureMappingFileResult mappings, string normalizedMarkdown)
    {
        if (TryDictionaryContains(mappings.Principals, key, normalizedMarkdown)
            || TryDictionaryContains(mappings.AzdoUsers, key, normalizedMarkdown)
            || TryDictionaryContains(mappings.AzdoGroups, key, normalizedMarkdown)
            || TryDictionaryContains(mappings.AzdoProjects, key, normalizedMarkdown)
            || TryDictionaryContains(mappings.AzdoRepositories, key, normalizedMarkdown))
        {
            return true;
        }

        foreach (var sub in mappings.Subscriptions)
        {
            if (string.Equals(sub.Id, key, StringComparison.OrdinalIgnoreCase)
                && normalizedMarkdown.Contains(sub.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var mg in mappings.ManagementGroups)
        {
            if (string.Equals(mg.Id, key, StringComparison.OrdinalIgnoreCase)
                && normalizedMarkdown.Contains(mg.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var tenant in mappings.Tenants)
        {
            if (string.Equals(tenant.Id, key, StringComparison.OrdinalIgnoreCase)
                && normalizedMarkdown.Contains(tenant.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var role in mappings.Roles)
        {
            if (string.Equals(role.Id, key, StringComparison.OrdinalIgnoreCase)
                && normalizedMarkdown.Contains(role.DisplayName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryDictionaryContains(FrozenDictionary<string, string> dict, string key, string normalizedMarkdown)
        => dict.TryGetValue(key, out var displayName)
           && !string.IsNullOrWhiteSpace(displayName)
           && normalizedMarkdown.Contains(displayName, StringComparison.OrdinalIgnoreCase);
}
