using System;
using Oocx.TfPlan2Md.MarkdownGeneration.Models;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Sets the changed-attributes summary of <c>azuredevops_build_definition</c> from name-matched variables.
/// The resource body is rendered by <c>BuildDefinitionRenderer</c>; this factory only fixes the summary.
/// Related issue: https://github.com/oocx/tfplan2md/issues/716.
/// </summary>
internal sealed class BuildDefinitionSummaryFactory : IResourceViewModelFactory
{
    /// <inheritdoc/>
    public void ApplyViewModel(ApplyViewModelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var change = context.ResourceChange.Change;
        var summary = AzureDevOpsVariableSummary.Build(
            context,
            ["variable"],
            BuildDefinitionExtractors.ExtractVariables(change.Before),
            BuildDefinitionExtractors.ExtractVariables(change.After),
            variable => variable.Name,
            _ => "variable",
            BuildDefinitionChangeBuilders.VariablesEqual);
        if (!string.IsNullOrEmpty(summary))
        {
            context.Model.ChangedAttributesSummary = summary;
        }
    }
}

/// <summary>
/// Sets the changed-attributes summary of <c>azuredevops_variable_group</c> from name-matched variables.
/// The resource body is rendered by the variable group renderer; this factory only fixes the summary.
/// Related issue: https://github.com/oocx/tfplan2md/issues/716.
/// </summary>
internal sealed class VariableGroupSummaryFactory : IResourceViewModelFactory
{
    /// <inheritdoc/>
    public void ApplyViewModel(ApplyViewModelContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var change = context.ResourceChange.Change;
        var summary = AzureDevOpsVariableSummary.Build(
            context,
            ["variable", "secret_variable"],
            VariableGroupExtractors.ExtractVariables(change.Before),
            VariableGroupExtractors.ExtractVariables(change.After),
            variable => variable.Name,
            variable => variable.IsSecret ? "secret_variable" : "variable",
            VariableGroupChangeBuilders.VariablesEqual);
        if (!string.IsNullOrEmpty(summary))
        {
            context.Model.ChangedAttributesSummary = summary;
        }
    }
}
