using System;
using System.Collections.Generic;
using System.Linq;
using Oocx.TfPlan2Md.MarkdownGeneration;
using Oocx.TfPlan2Md.MarkdownGeneration.Services;
using Oocx.TfPlan2Md.Parsing;
using Oocx.TfPlan2Md.Reporting;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Builds <see cref="VariableGroupViewModel"/> instances from Terraform plan data.
/// Related feature: docs/features/039-azdo-variable-group-template/specification.md.
/// </summary>
internal static class VariableGroupViewModelFactory
{
    /// <summary>
    /// Creates a view model for the provided variable group change.
    /// </summary>
    /// <param name="change">The resource change containing before/after state.</param>
    /// <param name="providerName">The provider name for semantic formatting.</param>
    /// <param name="largeValueFormat">Preferred large value format for diff rendering.</param>
    /// <param name="valueFormatterRegistry">Optional value formatter registry for length-threshold checks.</param>
    /// <param name="showSensitive">Whether per-element sensitivity marks are ignored (<c>--show-sensitive</c>).</param>
    /// <returns>Populated <see cref="VariableGroupViewModel"/>.</returns>
    public static VariableGroupViewModel Build(
        ResourceChange change,
        string providerName,
        LargeValueFormat largeValueFormat,
        ValueFormatterRegistry? valueFormatterRegistry = null,
        bool showSensitive = false)
    {
        var name = VariableGroupExtractors.ExtractName(change.Change.After) ?? VariableGroupExtractors.ExtractName(change.Change.Before);
        var description = VariableGroupExtractors.ExtractDescription(change.Change.After) ?? VariableGroupExtractors.ExtractDescription(change.Change.Before);

        var (beforeVariables, afterVariables) = AzureDevOpsVariablePairs.VariableGroup(change.Change, showSensitive);

        var actions = change.Change.Actions ?? Array.Empty<string>();
        var isCreate = actions.Contains("create") && !actions.Contains("delete") && !actions.Contains(TerraformActions.Forget);
        var isDeleteOrForget = (actions.Contains("delete") || actions.Contains(TerraformActions.Forget)) && !actions.Contains("create");
        var keyVaultBlocks = VariableGroupExtractors.ExtractKeyVaultBlocks(
            isDeleteOrForget ? change.Change.Before : (change.Change.After ?? change.Change.Before));

        if (isCreate)
        {
            return new VariableGroupViewModel
            {
                Name = name,
                Description = description,
                AfterVariables = VariableGroupFormatters.FormatVariableRows(afterVariables, providerName, valueFormatterRegistry),
                KeyVaultBlocks = keyVaultBlocks
            };
        }
        else if (isDeleteOrForget)
        {
            return new VariableGroupViewModel
            {
                Name = name,
                Description = description,
                BeforeVariables = VariableGroupFormatters.FormatVariableRows(beforeVariables, providerName, valueFormatterRegistry),
                KeyVaultBlocks = keyVaultBlocks
            };
        }
        else // update or replace
        {
            var added = VariableGroupChangeBuilders.BuildAdded(afterVariables, beforeVariables, providerName, valueFormatterRegistry);
            var removed = VariableGroupChangeBuilders.BuildRemoved(beforeVariables, afterVariables, providerName, valueFormatterRegistry);
            var modified = VariableGroupChangeBuilders.BuildModified(beforeVariables, afterVariables, largeValueFormat, providerName, valueFormatterRegistry);
            var unchanged = VariableGroupChangeBuilders.BuildUnchanged(beforeVariables, afterVariables, providerName, valueFormatterRegistry);

            var changeRows = new List<VariableChangeRowViewModel>();
            changeRows.AddRange(added);
            changeRows.AddRange(modified);
            changeRows.AddRange(removed);
            changeRows.AddRange(unchanged);

            return new VariableGroupViewModel
            {
                Name = name,
                Description = description,
                VariableChanges = changeRows,
                AfterVariables = VariableGroupFormatters.FormatVariableRows(afterVariables, providerName, valueFormatterRegistry),
                BeforeVariables = VariableGroupFormatters.FormatVariableRows(beforeVariables, providerName, valueFormatterRegistry),
                KeyVaultBlocks = keyVaultBlocks
            };
        }
    }
}

/// <summary>
/// Represents raw variable values extracted from Terraform plan.
/// </summary>
/// <param name="Name">The variable name.</param>
/// <param name="Value">The variable value.</param>
/// <param name="Enabled">Whether the variable is enabled.</param>
/// <param name="ContentType">The content type.</param>
/// <param name="Expires">The expiration value.</param>
/// <param name="IsSecret">Whether the value is secret: the element is in <c>secret_variable</c> or has <c>is_secret = true</c>.</param>
/// <param name="ExtraAttributes">Uncolumned non-empty attributes on the variable element, with marked values masked.</param>
internal record VariableValues(
    string Name,
    string? Value,
    bool? Enabled,
    string? ContentType,
    string? Expires,
    bool IsSecret,
    IReadOnlyDictionary<string, string>? ExtraAttributes = null)
{
    /// <summary>
    /// Gets the list the variable belongs to (<c>variable</c> or <c>secret_variable</c>), used to label summary entries.
    /// </summary>
    public string ListName { get; init; } = "variable";

    /// <summary>
    /// Gets the raw <c>secret_value</c>. It is only compared, so a rotated secret shows as a modified, masked row.
    /// </summary>
    public string? SecretValue { get; init; }

    /// <summary>
    /// Gets the column and extra fields covered by a sensitivity mark of this state; their cells show <c>(sensitive)</c>
    /// (docs/issues/167-rendering-fixes/analysis.md, D2/D3).
    /// </summary>
    public IReadOnlySet<string> MaskedFields { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets the fields of this instance that are known only after apply. The HTML report shows them when a name occurs more
    /// than once.
    /// </summary>
    public IReadOnlySet<string> UnknownFields { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets a value indicating whether a per-element sensitivity mark covers the name.
    /// </summary>
    public bool IsNameMasked => MaskedFields.Contains("name");

    /// <summary>
    /// Gets a value indicating whether a per-element sensitivity mark covers the value.
    /// </summary>
    public bool IsValueMasked => MaskedFields.Contains("value");

    /// <summary>
    /// Gets the uncolumned attributes to display, with masked ones replaced by <c>(sensitive)</c>. Comparisons use the
    /// raw <c>ExtraAttributes</c> (code review round 3, major 1).
    /// </summary>
    public IReadOnlyDictionary<string, string>? DisplayExtras => VariableSensitivity.MaskExtras(ExtraAttributes, MaskedFields);
}
