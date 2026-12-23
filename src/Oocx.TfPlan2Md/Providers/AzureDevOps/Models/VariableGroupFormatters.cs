using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Reporting;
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
    /// Cell for a name or value masked by a per-element sensitivity mark (docs/issues/167-rendering-fixes/analysis.md, D2).
    /// </summary>
    private const string MaskedCell = VariableSensitivity.MaskedCell;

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
        var sorted = new List<VariableValues>(variables);
        sorted.Sort(static (left, right) => string.CompareOrdinal(left.Name, right.Name));

        var rows = new List<VariableRowViewModel>(sorted.Count);
        foreach (var variable in sorted)
        {
            var isLarge = IsLargeValue(variable, providerName, valueFormatterRegistry);
            rows.Add(new VariableRowViewModel
            {
                Name = FormatName(variable),
                Value = isLarge ? "`(see Large values)`" : FormatVariableValue(variable, providerName, valueFormatterRegistry),
                Enabled = VariableSensitivity.Cell(variable.MaskedFields, "enabled", FormatEnabled(variable.Enabled)),
                ContentType = VariableSensitivity.Cell(variable.MaskedFields, "content_type", FormatOptionalString(variable.ContentType)),
                Expires = AppendExtrasSingle(VariableSensitivity.Cell(variable.MaskedFields, "expires", FormatOptionalString(variable.Expires)), variable.DisplayExtras),
                IsLargeValue = isLarge
            });
        }

        return rows;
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
        => CreateSingleStateChangeRow(AddedChange, ActionIcons.Add, variable, providerName, valueFormatterRegistry);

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
        => CreateSingleStateChangeRow(RemovedChange, ActionIcons.Delete, variable, providerName, valueFormatterRegistry);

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
        => CreateSingleStateChangeRow(UnchangedChange, ActionIcons.Unchanged, variable, providerName, valueFormatterRegistry);

    /// <summary>
    /// Creates a single-state change row (added, removed, or unchanged) avoiding duplicate mapping logic.
    /// </summary>
    /// <param name="change">Change classification label.</param>
    /// <param name="changeIcon">Icon corresponding to the change classification.</param>
    /// <param name="variable">Extracted variable values.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Formatted change row view model.</returns>
    private static VariableChangeRowViewModel CreateSingleStateChangeRow(
        string change,
        string changeIcon,
        VariableValues variable,
        string? providerName,
        ValueFormatterRegistry? valueFormatterRegistry)
    {
        var isLarge = IsLargeValue(variable, providerName, valueFormatterRegistry);
        return new VariableChangeRowViewModel
        {
            Change = change,
            ChangeIcon = changeIcon,
            Name = FormatName(variable),
            Value = isLarge ? "`(see Large values)`" : FormatVariableValue(variable, providerName, valueFormatterRegistry),
            Enabled = VariableSensitivity.Cell(variable.MaskedFields, "enabled", FormatEnabled(variable.Enabled)),
            ContentType = VariableSensitivity.Cell(variable.MaskedFields, "content_type", FormatOptionalString(variable.ContentType)),
            Expires = AppendExtrasSingle(VariableSensitivity.Cell(variable.MaskedFields, "expires", FormatOptionalString(variable.Expires)), variable.DisplayExtras),
            IsLargeValue = isLarge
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
        var isLarge = !(HidesValue(before) || HidesValue(after))
            && (IsLargeValue(before, providerName, valueFormatterRegistry)
                || IsLargeValue(after, providerName, valueFormatterRegistry));

        // Mask the side on which a variable is secret or marked; the other side stays visible.
        string valueDisplay;
        if (HidesValue(before) || HidesValue(after))
        {
            valueDisplay = VariableSensitivity.ValueCell(
                HidesValue(before) ? null : before.Value ?? string.Empty,
                HidesValue(after) ? null : after.Value ?? string.Empty,
                before.IsSecret || after.IsSecret,
                format);
        }
        else if (isLarge)
        {
            valueDisplay = "`(see Large values)`";
        }
        else
        {
            valueDisplay = FormatVariableValueDiff(before, after, format, providerName, valueFormatterRegistry);
        }

        return new VariableChangeRowViewModel
        {
            Change = ModifiedChange,
            ChangeIcon = ActionIcons.Update,
            Name = FormatName(after),
            Value = valueDisplay,
            Enabled = VariableSensitivity.DiffCell(before.MaskedFields, after.MaskedFields, "enabled", FormatEnabledDiff(before.Enabled, after.Enabled, format), ConvertBoolToString(before.Enabled), ConvertBoolToString(after.Enabled), format),
            ContentType = VariableSensitivity.DiffCell(before.MaskedFields, after.MaskedFields, "content_type", FormatOptionalDiff(before.ContentType, after.ContentType, format), before.ContentType, after.ContentType, format),
            Expires = AppendMaskedExtrasDiff(
                VariableSensitivity.DiffCell(before.MaskedFields, after.MaskedFields, "expires", FormatOptionalDiff(before.Expires, after.Expires, format), before.Expires, after.Expires, format),
                before.ExtraAttributes,
                after.ExtraAttributes,
                before.MaskedFields,
                after.MaskedFields,
                largeValueFormat),
            IsLargeValue = isLarge
        };
    }

    /// <summary>
    /// Formats the name cell; a name with a per-element sensitivity mark is masked (docs/issues/167-rendering-fixes/analysis.md, D3).
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <returns>The name cell.</returns>
    private static string FormatName(VariableValues variable)
        => variable.IsNameMasked ? MaskedCell : $"`{EscapeMarkdown(variable.Name)}`";

    /// <summary>
    /// Checks whether the value cell is masked, because the variable is secret or its value is marked sensitive.
    /// </summary>
    /// <param name="variable">The variable.</param>
    /// <returns><c>true</c> when the value must not be shown.</returns>
    private static bool HidesValue(VariableValues variable) => variable.IsSecret || variable.IsValueMasked;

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

        if (variable.IsValueMasked)
        {
            return MaskedCell;
        }

        if (string.IsNullOrEmpty(variable.Value))
        {
            return "-";
        }

        if (valueFormatterRegistry is not null)
        {
            var resolved = valueFormatterRegistry.TryFormatTable(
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
            var resolved = valueFormatterRegistry.TryFormatTable(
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
        if (HidesValue(variable))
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
