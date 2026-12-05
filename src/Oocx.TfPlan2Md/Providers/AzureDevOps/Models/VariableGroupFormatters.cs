using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using static Oocx.TfPlan2Md.MarkdownGeneration.MarkdownHelpers;
using static Oocx.TfPlan2Md.Providers.AzureDevOps.Models.AzureDevOpsFormatterHelpers;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Formats variable values and change rows for Azure DevOps variable group rendering.
/// </summary>
/// <remarks>
/// Extracted from VariableGroupViewModelFactory to improve maintainability.
/// Related feature: docs/features/039-azdo-variable-group-template/specification.md.
/// </remarks>
internal static class VariableGroupFormatters
{
    /// <summary>
    /// Formats variable values for create/delete tables.
    /// </summary>
    /// <param name="variables">Raw variable values.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <returns>Formatted variable rows.</returns>
    public static List<VariableRowViewModel> FormatVariableRows(
        IReadOnlyList<VariableValues> variables,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return variables
            .OrderBy(variable => variable.Name, StringComparer.Ordinal)
            .Select(variable => new VariableRowViewModel
            {
                Name = $"`{EscapeMarkdown(variable.Name)}`",
                Value = FormatVariableValue(variable, providerName, valueFormatterRegistry),
                Enabled = FormatEnabled(variable.Enabled),
                ContentType = FormatOptionalString(variable.ContentType),
                Expires = FormatOptionalString(variable.Expires),
                IsLargeValue = IsLargeValue(variable, providerName, valueFormatterRegistry)
            })
            .ToList();
    }

    /// <summary>
    /// Creates a formatted row for an added variable.
    /// </summary>
    /// <param name="variable">Variable values from the after state.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <returns>Formatted change row.</returns>
    public static VariableChangeRowViewModel CreateAddedRow(
        VariableValues variable,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return new VariableChangeRowViewModel
        {
            Change = AddedChange,
            ChangeIcon = ActionIcons.Add,
            Name = $"`{EscapeMarkdown(variable.Name)}`",
            Value = FormatVariableValue(variable, providerName, valueFormatterRegistry),
            Enabled = FormatEnabled(variable.Enabled),
            ContentType = FormatOptionalString(variable.ContentType),
            Expires = FormatOptionalString(variable.Expires),
            IsLargeValue = IsLargeValue(variable, providerName, valueFormatterRegistry)
        };
    }

    /// <summary>
    /// Creates a formatted row for a removed variable.
    /// </summary>
    /// <param name="variable">Variable values from the before state.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <returns>Formatted change row.</returns>
    public static VariableChangeRowViewModel CreateRemovedRow(
        VariableValues variable,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return new VariableChangeRowViewModel
        {
            Change = RemovedChange,
            ChangeIcon = ActionIcons.Delete,
            Name = $"`{EscapeMarkdown(variable.Name)}`",
            Value = FormatVariableValue(variable, providerName, valueFormatterRegistry),
            Enabled = FormatEnabled(variable.Enabled),
            ContentType = FormatOptionalString(variable.ContentType),
            Expires = FormatOptionalString(variable.Expires),
            IsLargeValue = IsLargeValue(variable, providerName, valueFormatterRegistry)
        };
    }

    /// <summary>
    /// Creates a formatted row for an unchanged variable.
    /// </summary>
    /// <param name="variable">Variable values.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <returns>Formatted change row.</returns>
    public static VariableChangeRowViewModel CreateUnchangedRow(
        VariableValues variable,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return new VariableChangeRowViewModel
        {
            Change = UnchangedChange,
            ChangeIcon = ActionIcons.Unchanged,
            Name = $"`{EscapeMarkdown(variable.Name)}`",
            Value = FormatVariableValue(variable, providerName, valueFormatterRegistry),
            Enabled = FormatEnabled(variable.Enabled),
            ContentType = FormatOptionalString(variable.ContentType),
            Expires = FormatOptionalString(variable.Expires),
            IsLargeValue = IsLargeValue(variable, providerName, valueFormatterRegistry)
        };
    }

    /// <summary>
    /// Creates a formatted diff row for a modified variable.
    /// </summary>
    /// <param name="before">Variable values before the change.</param>
    /// <param name="after">Variable values after the change.</param>
    /// <param name="largeValueFormat">Preferred diff format.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <returns>Formatted diff row.</returns>
    public static VariableChangeRowViewModel CreateDiffRow(
        VariableValues before,
        VariableValues after,
        LargeValueFormat largeValueFormat,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        var format = largeValueFormat.ToString();

        // For secret variables, always show masked value (no diff).
        // Mask when either side is secret to prevent leaking values during
        // is_secret transitions (e.g., secret → non-secret would expose the old value).
        // Related issue: docs/issues/098-sensitive-info-exposure/analysis.md.
        var valueDisplay = (before.IsSecret || after.IsSecret)
            ? "`(sensitive / hidden)`"
            : FormatVariableValueDiff(before, after, format, providerName, valueFormatterRegistry);

        var isLarge = !(before.IsSecret || after.IsSecret)
            && (IsLargeValue(before, providerName, valueFormatterRegistry)
                || IsLargeValue(after, providerName, valueFormatterRegistry));

        return new VariableChangeRowViewModel
        {
            Change = ModifiedChange,
            ChangeIcon = ActionIcons.Update,
            Name = $"`{EscapeMarkdown(after.Name)}`",
            Value = valueDisplay,
            Enabled = FormatEnabledDiff(before.Enabled, after.Enabled, format),
            ContentType = FormatOptionalDiff(before.ContentType, after.ContentType, format),
            Expires = FormatOptionalDiff(before.Expires, after.Expires, format),
            IsLargeValue = isLarge
        };
    }

    /// <summary>
    /// Formats a variable value, showing "(sensitive / hidden)" for secrets.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted value.</returns>
    private static string FormatVariableValue(
        VariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (variable.IsSecret)
        {
            return "`(sensitive / hidden)`";
        }

        if (string.IsNullOrEmpty(variable.Value))
        {
            return "-";
        }

        if (valueFormatterRegistry is not null)
        {
            var resolved = valueFormatterRegistry.TryFormat(
                new ServiceResolutionContext(providerName, "azuredevops_variable_group", "value", variable.Value));
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                return resolved;
            }
        }

        return $"`{EscapeMarkdown(variable.Value)}`";
    }

    /// <summary>
    /// Formats a variable value diff while resolving formatter-matched values when available.
    /// </summary>
    /// <param name="before">Variable values before the change.</param>
    /// <param name="after">Variable values after the change.</param>
    /// <param name="format">Diff format string.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted diff or single value.</returns>
    private static string FormatVariableValueDiff(
        VariableValues before,
        VariableValues after,
        string format,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (string.Equals(before.Value, after.Value, StringComparison.Ordinal)
            && !string.IsNullOrEmpty(after.Value)
            && valueFormatterRegistry is not null)
        {
            var resolved = valueFormatterRegistry.TryFormat(
                new ServiceResolutionContext(providerName, "azuredevops_variable_group", "value", after.Value));
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                return resolved;
            }
        }

        var beforePlain = ResolvePlainLargeValue(
            before.Value, "value", providerName, "azuredevops_variable_group", valueFormatterRegistry, null);
        var afterPlain = ResolvePlainLargeValue(
            after.Value, "value", providerName, "azuredevops_variable_group", valueFormatterRegistry, null);
        return FormatDiff(beforePlain, afterPlain, format);
    }

    /// <summary>
    /// Formats an enabled boolean value or displays dash for null.
    /// </summary>
    /// <param name="enabled">The enabled value.</param>
    /// <returns>Formatted string.</returns>
    private static string FormatEnabled(bool? enabled)
    {
        if (enabled == null)
        {
            return "-";
        }

        return enabled.Value ? "`true`" : "`false`";
    }

    /// <summary>
    /// Formats an enabled boolean diff.
    /// </summary>
    /// <param name="before">Before value.</param>
    /// <param name="after">After value.</param>
    /// <param name="format">Diff format.</param>
    /// <returns>Formatted diff or single value.</returns>
    private static string FormatEnabledDiff(bool? before, bool? after, string format)
    {
        // Use "-" placeholder for null values in diffs (consistent with initial null rendering)
        var beforeStr = ConvertBoolToString(before);
        var afterStr = ConvertBoolToString(after);

        if (beforeStr == afterStr)
        {
            return FormatEnabled(after);
        }

        return FormatDiff(beforeStr, afterStr, format);
    }

    /// <summary>
    /// Formats an optional string diff.
    /// </summary>
    /// <param name="before">Before value.</param>
    /// <param name="after">After value.</param>
    /// <param name="format">Diff format.</param>
    /// <returns>Formatted diff or single value.</returns>
    private static string FormatOptionalDiff(string? before, string? after, string format)
    {
        // Use "-" placeholder for null/empty values in diffs (consistent with initial null rendering)
        var beforeStr = string.IsNullOrEmpty(before) ? "-" : before;
        var afterStr = string.IsNullOrEmpty(after) ? "-" : after;

        if (beforeStr == afterStr)
        {
            return FormatOptionalString(after);
        }

        return FormatDiff(beforeStr, afterStr, format);
    }

    /// <summary>
    /// Determines if a variable value should be treated as large.
    /// Secret variables are never large (value is masked). Single-line values exceeding 100 characters
    /// remain inline when a registered value formatter resolves them.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>True if large; otherwise false.</returns>
    private static bool IsLargeValue(
        VariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        if (variable.IsSecret)
        {
            return false;
        }

        return MarkdownHelpers.IsLargeValue(
            variable.Value,
            providerName,
            "azuredevops_variable_group",
            "value",
            valueFormatterRegistry);
    }
}
