using System;
using System.Collections.Generic;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.Providers.AzureDevOps.Models;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Renderers;

/// <summary>
/// Captures prepared header/block delegation flags, secret-safe path exclusions, and visible variable rows
/// for <see cref="VariableGroupRenderer"/>.
/// </summary>
/// <param name="DelegatedHeaders">Header fields delegated to the default attribute table.</param>
/// <param name="RenderCustomKeyVault">Whether Key Vault integration uses the custom summary table.</param>
/// <param name="VisibleChanges">Visible variable change rows after unchanged filtering.</param>
/// <param name="HasCustomContent">Whether any custom section emitted content.</param>
/// <param name="ExcludePath">Predicate excluding paths already rendered by custom sections.</param>
internal sealed record PreparedVariableGroupState(
    HashSet<string> DelegatedHeaders,
    bool RenderCustomKeyVault,
    IReadOnlyList<VariableChangeRowViewModel> VisibleChanges,
    bool HasCustomContent,
    Func<string, bool> ExcludePath);

/// <summary>
/// Computes secret-safe exclusion filters and visible variable rows for <see cref="VariableGroupCompositionOptionsBuilder"/>.
/// </summary>
internal static class VariableGroupExclusionFilter
{
    /// <summary>
    /// Top-level header attributes rendered in custom paragraphs when single-sided, small, and unchanged.
    /// </summary>
    private static readonly HashSet<string> HeaderAttributeNames = new(StringComparer.Ordinal)
    {
        "name",
        "description"
    };

    /// <summary>
    /// Computes exclusion predicates and custom-section visibility flags for a variable group change.
    /// </summary>
    /// <param name="change">The variable group resource change model.</param>
    /// <param name="viewModel">Built variable group view model.</param>
    /// <param name="showUnchangedValues">Whether unchanged variable rows should remain visible.</param>
    /// <returns>Prepared <see cref="PreparedVariableGroupState"/> instance.</returns>
    internal static PreparedVariableGroupState Prepare(
        ResourceChangeModel change,
        VariableGroupViewModel viewModel,
        bool showUnchangedValues)
    {
        var isUpdateOrReplace = AzureDevOpsCompositionSupport.IsUpdateOrReplace(change);
        var visibleChanges = FilterVisibleChanges(viewModel.VariableChanges, isUpdateOrReplace, showUnchangedValues);

        var delegatedHeaders = AzureDevOpsCompositionSupport.GetDelegatedHeaderAttributes(change, HeaderAttributeNames);
        var renderCustomKeyVault = viewModel.KeyVaultBlocks.Count > 0
            && AzureDevOpsCompositionSupport.CanRenderCustomBlock(change, "key_vault");
        var secretNames = CollectSecretVariableNames(
            change.ResourceChange!.Change.Before,
            change.ResourceChange.Change.After);
        var largeVariablePaths = AzureDevOpsCompositionSupport.GetLargeNonSecretVariableValuePaths(change, secretNames);

        var hasCustomContent = (!delegatedHeaders.Contains("name") && !string.IsNullOrWhiteSpace(viewModel.Name))
            || (!delegatedHeaders.Contains("description") && !string.IsNullOrWhiteSpace(viewModel.Description))
            || renderCustomKeyVault
            || visibleChanges.Count > 0
            || (!isUpdateOrReplace && (viewModel.AfterVariables.Count > 0 || viewModel.BeforeVariables.Count > 0));

        bool ExcludePath(string path) => ShouldExcludePath(path, delegatedHeaders, renderCustomKeyVault, largeVariablePaths);
        return new PreparedVariableGroupState(delegatedHeaders, renderCustomKeyVault, visibleChanges, hasCustomContent, ExcludePath);
    }

    /// <summary>
    /// Filters unchanged variable rows out on update/replace unless <c>--show-unchanged-values</c> is enabled.
    /// </summary>
    /// <param name="rows">All precomputed variable change rows.</param>
    /// <param name="isUpdateOrReplace">Whether the resource action is update or replace.</param>
    /// <param name="showUnchanged">Whether unchanged rows are preserved.</param>
    /// <returns>Visible variable change rows.</returns>
    private static IReadOnlyList<VariableChangeRowViewModel> FilterVisibleChanges(
        IReadOnlyList<VariableChangeRowViewModel> rows,
        bool isUpdateOrReplace,
        bool showUnchanged)
    {
        if (!isUpdateOrReplace || showUnchanged)
        {
            return rows;
        }

        var visible = new List<VariableChangeRowViewModel>(rows.Count);
        foreach (var row in rows)
        {
            if (!string.Equals(row.ChangeIcon, ActionIcons.Unchanged, StringComparison.Ordinal))
            {
                visible.Add(row);
            }
        }

        return visible;
    }

    /// <summary>
    /// Collects all variable names marked as secret on either the before or after state.
    /// </summary>
    /// <param name="beforeState">Before JSON payload.</param>
    /// <param name="afterState">After JSON payload.</param>
    /// <returns>Case-insensitive set of secret variable names.</returns>
    internal static HashSet<string> CollectSecretVariableNames(object? beforeState, object? afterState)
    {
        var secretNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddSecrets(beforeState, secretNames);
        AddSecrets(afterState, secretNames);
        return secretNames;
    }

    /// <summary>
    /// Adds secret variable names from one side of a variable group state payload.
    /// </summary>
    /// <param name="state">Before or after state object.</param>
    /// <param name="secretNames">Accumulator for secret variable names.</param>
    private static void AddSecrets(object? state, HashSet<string> secretNames)
    {
        foreach (var v in VariableGroupExtractors.ExtractVariables(state))
        {
            if (v.IsSecret && !string.IsNullOrEmpty(v.Name))
            {
                secretNames.Add(v.Name);
            }
        }
    }

    /// <summary>
    /// Determines whether an attribute path is already consumed by custom variable group sections.
    /// </summary>
    /// <param name="path">Flattened attribute path.</param>
    /// <param name="delegatedHeaders">Header fields delegated back to the default attribute table.</param>
    /// <param name="renderCustomKeyVault">Whether Key Vault integration is rendered as a custom section.</param>
    /// <param name="largeVariablePaths">Non-secret large variable value paths retained for <c>Large values</c>.</param>
    /// <returns><c>true</c> if excluded; otherwise <c>false</c>.</returns>
    private static bool ShouldExcludePath(
        string path,
        HashSet<string> delegatedHeaders,
        bool renderCustomKeyVault,
        HashSet<string> largeVariablePaths)
    {
        if (HeaderAttributeNames.Contains(path))
        {
            return !delegatedHeaders.Contains(path);
        }

        if (renderCustomKeyVault && AzureDevOpsCompositionSupport.MatchesBlockPath(path, "key_vault"))
        {
            return true;
        }

        return AzureDevOpsCompositionSupport.ShouldExcludeVariablePath(path, largeVariablePaths);
    }
}
