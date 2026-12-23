using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Builds change row view models for Azure DevOps variable group variables.
/// </summary>
/// <remarks>
/// Extracted from VariableGroupViewModelFactory to improve maintainability.
/// Related feature: docs/features/039-azdo-variable-group-template/specification.md.
/// </remarks>
internal static class VariableGroupChangeBuilders
{
    /// <summary>
    /// Builds change rows for variables that only exist in the after state.
    /// </summary>
    /// <param name="afterVariables">Variables from the after state.</param>
    /// <param name="beforeVariables">Variables from the before state.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Ordered added variable rows.</returns>
    public static List<VariableChangeRowViewModel> BuildAdded(
        IReadOnlyList<VariableValues> afterVariables,
        IReadOnlyList<VariableValues> beforeVariables,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return Match(beforeVariables, afterVariables).Added
            .OrderBy(variable => variable.Name, StringComparer.Ordinal)
            .Select(variable => VariableGroupFormatters.CreateAddedRow(variable, providerName, valueFormatterRegistry))
            .ToList();
    }

    /// <summary>
    /// Builds change rows for variables that only exist in the before state.
    /// </summary>
    /// <param name="beforeVariables">Variables from the before state.</param>
    /// <param name="afterVariables">Variables from the after state.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Ordered removed variable rows.</returns>
    public static List<VariableChangeRowViewModel> BuildRemoved(
        IReadOnlyList<VariableValues> beforeVariables,
        IReadOnlyList<VariableValues> afterVariables,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return Match(beforeVariables, afterVariables).Removed
            .OrderBy(variable => variable.Name, StringComparer.Ordinal)
            .Select(variable => VariableGroupFormatters.CreateRemovedRow(variable, providerName, valueFormatterRegistry))
            .ToList();
    }

    /// <summary>
    /// Builds change rows for variables that exist in both states but differ.
    /// </summary>
    /// <param name="beforeVariables">Variables from the before state.</param>
    /// <param name="afterVariables">Variables from the after state.</param>
    /// <param name="largeValueFormat">Preferred diff format.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Ordered modified variable rows.</returns>
    public static List<VariableChangeRowViewModel> BuildModified(
        IReadOnlyList<VariableValues> beforeVariables,
        IReadOnlyList<VariableValues> afterVariables,
        LargeValueFormat largeValueFormat,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return Match(beforeVariables, afterVariables).Changed
            .OrderBy(pair => pair.After.Name, StringComparer.Ordinal)
            .Select(pair => VariableGroupFormatters.CreateDiffRow(pair.Before, pair.After, largeValueFormat, providerName, valueFormatterRegistry))
            .ToList();
    }

    /// <summary>
    /// Builds change rows for variables that remain unchanged between states.
    /// </summary>
    /// <param name="beforeVariables">Variables from the before state.</param>
    /// <param name="afterVariables">Variables from the after state.</param>
    /// <param name="providerName">The Terraform provider name.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry.</param>
    /// <returns>Ordered unchanged variable rows.</returns>
    public static List<VariableChangeRowViewModel> BuildUnchanged(
        IReadOnlyList<VariableValues> beforeVariables,
        IReadOnlyList<VariableValues> afterVariables,
        string? providerName = null,
        ValueFormatterRegistry? valueFormatterRegistry = null)
    {
        return Match(beforeVariables, afterVariables).Unchanged
            .OrderBy(pair => pair.After.Name, StringComparer.Ordinal)
            .Select(pair => VariableGroupFormatters.CreateUnchangedRow(pair.After, providerName, valueFormatterRegistry))
            .ToList();
    }

    /// <summary>
    /// Pairs the variables of both states.
    /// </summary>
    /// <param name="beforeVariables">Variables from the before state.</param>
    /// <param name="afterVariables">Variables from the after state.</param>
    /// <returns>The pairs and the variables without a partner.</returns>
    private static AzureDevOpsVariableMatches<VariableValues> Match(IReadOnlyList<VariableValues> beforeVariables, IReadOnlyList<VariableValues> afterVariables)
        => AzureDevOpsVariableMatches<VariableValues>.Create(beforeVariables, afterVariables, variable => variable.Name, VariablesEqual);

    /// <summary>
    /// Determines if two variables are equal across standard and uncolumned attributes.
    /// </summary>
    /// <param name="before">Before variable.</param>
    /// <param name="after">After variable.</param>
    /// <returns>True if equal; otherwise false.</returns>
    internal static bool VariablesEqual(VariableValues before, VariableValues after)
    {
        return before.Value == after.Value
            && before.Enabled == after.Enabled
            && before.ContentType == after.ContentType
            && before.Expires == after.Expires
            && before.IsSecret == after.IsSecret
            && before.SecretValue == after.SecretValue
            && AzureDevOpsFormatterHelpers.ExtrasEqual(before.ExtraAttributes, after.ExtraAttributes);
    }
}
