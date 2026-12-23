using System.Collections.Generic;
using Oocx.TfPlan2Md.Parsing;

namespace Oocx.TfPlan2Md.Providers.AzureDevOps.Models;

/// <summary>
/// Extracts the variables of both sides of a variable group or build definition change and applies the either-side
/// rule to their sensitivity marks, so the view model and the summary factories see the same masked fields.
/// Related issue: docs/issues/167-rendering-fixes/analysis.md (scope D, code review round 3).
/// </summary>
internal static class AzureDevOpsVariablePairs
{
    /// <summary>
    /// Extracts the variable group variables of both sides.
    /// </summary>
    /// <param name="change">The Terraform change with before and after state and sensitivity.</param>
    /// <param name="showSensitive">Whether sensitivity marks are ignored (<c>--show-sensitive</c>).</param>
    /// <returns>The before and after variables.</returns>
    internal static (IReadOnlyList<VariableValues> Before, IReadOnlyList<VariableValues> After) VariableGroup(Change change, bool showSensitive)
        => RenamedSecretVariables.Share(VariableSensitivity.ShareMasks(
            VariableGroupExtractors.ExtractVariables(change.Before, showSensitive ? null : change.BeforeSensitive),
            VariableGroupExtractors.ExtractVariables(change.After, showSensitive ? null : change.AfterSensitive),
            variable => variable.Name,
            variable => variable.MaskedFields,
            (variable, masks) => variable with { MaskedFields = masks }),
            variable => new RenamedSecretVariables.NamedValue(variable.Name, variable.Value, variable.IsSecret && !showSensitive, variable.MaskedFields, showSensitive ? null : variable.SecretValue),
            (variable, masks) => variable with { MaskedFields = masks });

    /// <summary>
    /// Extracts the build definition variables of both sides.
    /// </summary>
    /// <param name="change">The Terraform change with before and after state and sensitivity.</param>
    /// <param name="showSensitive">Whether sensitivity marks are ignored (<c>--show-sensitive</c>).</param>
    /// <returns>The before and after variables.</returns>
    internal static (IReadOnlyList<BuildDefinitionVariableValues> Before, IReadOnlyList<BuildDefinitionVariableValues> After) BuildDefinition(Change change, bool showSensitive)
        => RenamedSecretVariables.Share(VariableSensitivity.ShareMasks(
            BuildDefinitionExtractors.ExtractVariables(change.Before, showSensitive ? null : change.BeforeSensitive),
            BuildDefinitionExtractors.ExtractVariables(change.After, showSensitive ? null : change.AfterSensitive),
            variable => variable.Name,
            variable => variable.MaskedFields,
            (variable, masks) => variable with { MaskedFields = masks }),
            variable => new RenamedSecretVariables.NamedValue(variable.Name, variable.Value, variable.IsSecret && !showSensitive, variable.MaskedFields, showSensitive ? null : variable.SecretValue),
            (variable, masks) => variable with { MaskedFields = masks });
}
